using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Reservations.ChangeLaneBookingTimes;

/// <summary>
/// PATCH /reservations/{id}/lane-bookings: a staff member changes the start, the end or both of one
/// or more lane bookings of a reservation, all or nothing, under the rules of creating a reservation,
/// with JSON Merge Patch semantics inside each item (ADR 0007). The reservation's own former time
/// ranges do not count as conflicts.
/// </summary>
public sealed class ChangeLaneBookingTimes : IEndpoint
{
    public sealed record ChangeResponse(LaneBookingResponse[] LaneBookings);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneBookingResponse(Guid LaneId, int LaneNumber, DateTime Start, DateTime End);

    public sealed record ConflictResponse(Guid LaneId, DateTime Start, DateTime End);

    public sealed record LaneOutageResponse(Guid Id, Guid LaneId, DateTime Start, DateTime End);

    /// <summary>One item of the request: the fields it sends are <see cref="Start"/> and <see cref="End"/> (null when not sent).</summary>
    private sealed record Item(Guid LaneId, JsonElement? Start, JsonElement? End, string[] UnknownFields);

    private sealed record Obstacles(ConflictResponse[] Conflicts, LaneOutageResponse[] Outages)
    {
        public bool Any => Conflicts.Length > 0 || Outages.Length > 0;
    }

    private abstract record Outcome;

    private sealed record NotFound : Outcome;

    private sealed record Invalid(Dictionary<string, string[]> Errors) : Outcome;

    private sealed record Cancelled : Outcome;

    private sealed record Blocked(Obstacles Obstacles) : Outcome;

    private sealed record Changed(ChangeResponse Response) : Outcome;

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("/reservations/{id:guid}/lane-bookings", Handle)
            .WithName(nameof(ChangeLaneBookingTimes))
            .WithTags("Reservations");

    public static async Task<Results<Ok<ChangeResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        Guid id, HttpRequest request, ReservrDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        (Dictionary<string, JsonElement> TopLevel, Item[] Items) body;
        try
        {
            body = await ReadAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is malformed: send a JSON object with laneBookings, an array of objects with a laneId.");
        }

        var now = timeProvider.GetUtcNow();
        var outcome = await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // The lanes of the reservation never change, so they can be read before they are locked.
            // They are locked in id order, as when a reservation is created, so concurrent requests
            // for the same lanes wait for each other instead of deadlocking.
            var laneIds = await db.LaneBookings
                .AsNoTracking()
                .Where(b => b.ReservationId == id)
                .Select(b => b.LaneId)
                .OrderBy(l => l)
                .ToArrayAsync(ct);
            if (laneIds.Length == 0)
            {
                return new NotFound();
            }

            await db.Database.ExecuteSqlAsync($"SELECT id FROM lanes WHERE id = ANY({laneIds}) ORDER BY id FOR UPDATE", ct);

            // Read after the lock, so that a concurrent change of this reservation is not overwritten from stale values.
            var reservation = await db.Reservations.Include(r => r.LaneBookings).SingleOrDefaultAsync(r => r.Id == id, ct);
            if (reservation is null)
            {
                return new NotFound();
            }

            var (changes, errors) = Validate(body.TopLevel, body.Items, reservation, now);
            if (errors.Count > 0)
            {
                return (Outcome)new Invalid(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            }

            if (reservation.IsCancelled)
            {
                return new Cancelled();
            }

            var moved = changes
                .Select(c => (c.LaneId, Current: reservation.LaneBookings.Single(b => b.LaneId == c.LaneId), c.Start, c.End))
                .Where(c => c.Current.Start != c.Start || c.Current.End != c.End)
                .Select(c => (c.LaneId, c.Start, c.End))
                .ToArray();
            var found = await FindObstaclesAsync(db, id, moved, ct);
            if (found.Any)
            {
                return new Blocked(found);
            }

            reservation.ChangeLaneBookingTimes(changes.Select(c => (c.LaneId, (DateTimeOffset?)c.Start, (DateTimeOffset?)c.End)), now);
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new Changed(await ToResponseAsync(db, reservation, ct));
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                               {
                                                   SqlState: PostgresErrorCodes.ExclusionViolation,
                                                   ConstraintName: LaneBookingConfiguration.NoConflictConstraintName,
                                               })
            {
                // The exclusion constraint, not the lookup above, is what guarantees no conflict.
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return new Blocked(await FindObstaclesAsync(db, id, moved, ct));
            }
        }, cancellationToken);

        switch (outcome)
        {
            case Invalid invalid:
                return TypedResults.ValidationProblem(invalid.Errors);
            case Cancelled:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict, title: "A cancelled reservation cannot be changed.");
            case Blocked blocked:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "A lane is already booked or out of service for part of the requested time.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["conflicts"] = blocked.Obstacles.Conflicts,
                        ["outages"] = blocked.Obstacles.Outages,
                    });
            case Changed changed:
                return TypedResults.Ok(changed.Response);
            default:
                return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No reservation has this id.");
        }
    }

    /// <summary>
    /// Checks every item and returns the resulting time range of each lane booking it names, with
    /// every error found, keyed by field path (spec 0008, R2, R3, R5, R10). A check is skipped only when
    /// it cannot be evaluated: an order or length is checked once both times could be read.
    /// </summary>
    private static (List<(Guid LaneId, DateTimeOffset Start, DateTimeOffset End)> Changes, Dictionary<string, List<string>> Errors) Validate(
        Dictionary<string, JsonElement> topLevel, Item[] items, Reservation reservation, DateTimeOffset now)
    {
        var errors = new Dictionary<string, List<string>>();
        foreach (var key in topLevel.Keys.Where(k => k != "laneBookings"))
        {
            AddError(errors, key, "Only laneBookings can be changed.");
        }

        var changes = new List<(Guid LaneId, DateTimeOffset Start, DateTimeOffset End)>();
        var seenLanes = new HashSet<Guid>();
        var resultingRanges = new Dictionary<Guid, (DateTimeOffset Start, DateTimeOffset End)>();
        var allTimeRangesValid = true;
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            foreach (var unknownField in item.UnknownFields)
            {
                AddError(errors, $"laneBookings[{i}].{unknownField}", "Only laneId, start and end can be sent.");
            }

            var current = reservation.LaneBookings.SingleOrDefault(b => b.LaneId == item.LaneId);
            if (current is null)
            {
                AddError(errors, $"laneBookings[{i}].laneId", "The reservation has no lane booking on this lane.");
                continue;
            }

            if (!seenLanes.Add(item.LaneId))
            {
                AddError(errors, $"laneBookings[{i}].laneId", "A lane appears at most once in a change.");
                continue;
            }

            var start = current.Start;
            var end = current.End;
            var startOk = true;
            var endOk = true;
            if (item.Start is { } startJson)
            {
                startOk = TryParseTime(startJson, out start);
                if (!startOk)
                {
                    AddError(errors, $"laneBookings[{i}].start", TimeFormatMessage);
                }
                else
                {
                    if (!LaneBooking.IsOnGrid(start))
                    {
                        AddError(errors, $"laneBookings[{i}].start", "A lane booking starts on a whole or half hour.");
                    }

                    if (start != current.Start && start < now)
                    {
                        AddError(errors, $"laneBookings[{i}].start", "A start that changes is not in the past.");
                    }
                }
            }

            if (item.End is { } endJson)
            {
                endOk = TryParseTime(endJson, out end);
                if (!endOk)
                {
                    AddError(errors, $"laneBookings[{i}].end", TimeFormatMessage);
                }
                else if (!LaneBooking.IsOnGrid(end))
                {
                    AddError(errors, $"laneBookings[{i}].end", "A lane booking ends on a whole or half hour.");
                }
            }

            if (!startOk || !endOk)
            {
                allTimeRangesValid = false;
                continue;
            }

            if (end > start)
            {
                resultingRanges[item.LaneId] = (start, end);
            }
            else
            {
                allTimeRangesValid = false;
            }

            // An error of order or length is on the field the request changes, and on end when it changes both.
            var field = item.End is null ? "start" : "end";
            if (end <= start)
            {
                AddError(errors, $"laneBookings[{i}].{field}", "A lane booking ends after it starts.");
            }
            else if (!LaneBooking.IsAllowedLength(start, end))
            {
                AddError(errors, $"laneBookings[{i}].{field}",
                    $"A lane booking lasts from {LaneBooking.MinLength.TotalMinutes} to {LaneBooking.MaxLength.TotalMinutes} minutes.");
            }
            else
            {
                changes.Add((item.LaneId, start, end));
            }
        }

        if (allTimeRangesValid)
        {
            var resulting = reservation.LaneBookings
                .Select(b => resultingRanges.TryGetValue(b.LaneId, out var range) ? range : (b.Start, b.End));
            if (!Reservation.HaveSharedTime(resulting))
            {
                AddError(errors, "laneBookings", "All lane bookings must share at least one instant.");
            }
        }

        return (changes, errors);
    }

    /// <summary>
    /// The moved lane bookings that overlap a lane booking of another reservation that is not cancelled
    /// (in the order of the request), and the lane outages they overlap (ordered by the position of
    /// their lane in the request, then by start).
    /// </summary>
    private static async Task<Obstacles> FindObstaclesAsync(
        ReservrDbContext db,
        Guid reservationId,
        (Guid LaneId, DateTimeOffset Start, DateTimeOffset End)[] moved,
        CancellationToken cancellationToken)
    {
        if (moved.Length == 0)
        {
            return new Obstacles([], []);
        }

        var laneIds = moved.Select(m => m.LaneId).ToArray();
        var from = moved.Min(m => m.Start);
        var to = moved.Max(m => m.End);
        var bookings = await db.LaneBookings
            .AsNoTracking()
            .Where(b => !b.IsCancelled && b.ReservationId != reservationId && laneIds.Contains(b.LaneId) && b.Start < to && b.End > from)
            .Select(b => new { b.LaneId, b.Start, b.End })
            .ToListAsync(cancellationToken);
        var outages = await db.LaneOutages
            .AsNoTracking()
            .Where(o => laneIds.Contains(o.LaneId) && o.Start < to && o.End > from)
            .ToListAsync(cancellationToken);

        return new Obstacles(
            moved
                .Where(m => bookings.Any(b => b.LaneId == m.LaneId && b.Start < m.End && b.End > m.Start))
                .Select(m => new ConflictResponse(m.LaneId, m.Start.UtcDateTime, m.End.UtcDateTime))
                .ToArray(),
            moved
                .SelectMany(m => outages.Where(o => o.LaneId == m.LaneId && o.Start < m.End && o.End > m.Start).OrderBy(o => o.Start))
                .Select(o => new LaneOutageResponse(o.Id, o.LaneId, o.Start.UtcDateTime, o.End.UtcDateTime))
                .ToArray());
    }

    private static async Task<ChangeResponse> ToResponseAsync(ReservrDbContext db, Reservation reservation, CancellationToken cancellationToken)
    {
        var laneIds = reservation.LaneBookings.Select(b => b.LaneId).ToArray();
        var numbers = await db.Lanes
            .AsNoTracking()
            .Where(l => laneIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.Number, cancellationToken);
        return new ChangeResponse(reservation.LaneBookings
            .OrderBy(b => b.Start)
            .ThenBy(b => numbers[b.LaneId])
            .Select(b => new LaneBookingResponse(b.LaneId, numbers[b.LaneId], b.Start.UtcDateTime, b.End.UtcDateTime))
            .ToArray());
    }

    /// <summary>
    /// Reads the body. Anything that is not a JSON object, a <c>laneBookings</c> that is not an array of
    /// objects, an item without a GUID <c>laneId</c> or a time that is neither a string nor null is malformed
    /// (spec 0008, R11); a time that is null or cannot be read as one is a validation error instead.
    /// </summary>
    private static async Task<(Dictionary<string, JsonElement> TopLevel, Item[] Items)> ReadAsync(
        HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("The body is not a JSON object.");
        }

        var topLevel = new Dictionary<string, JsonElement>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            topLevel[property.Name] = property.Value.Clone();
        }

        if (!topLevel.TryGetValue("laneBookings", out var laneBookings))
        {
            return (topLevel, []);
        }

        if (laneBookings.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("laneBookings is not an array.");
        }

        var items = new List<Item>();
        foreach (var element in laneBookings.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("A lane booking is not an object.");
            }

            Guid? laneId = null;
            JsonElement? start = null;
            JsonElement? end = null;
            var unknown = new List<string>();
            foreach (var property in element.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "laneId":
                        laneId = property.Value.ValueKind == JsonValueKind.String && property.Value.TryGetGuid(out var guid)
                            ? guid
                            : throw new InvalidOperationException("laneId is not a GUID.");
                        break;
                    case "start":
                        start = RequireStringOrNull(property.Value);
                        break;
                    case "end":
                        end = RequireStringOrNull(property.Value);
                        break;
                    default:
                        unknown.Add(property.Name);
                        break;
                }
            }

            items.Add(new Item(
                laneId ?? throw new InvalidOperationException("laneId is missing."), start, end, unknown.ToArray()));
        }

        return (topLevel, items.ToArray());
    }

    private static JsonElement RequireStringOrNull(JsonElement value) =>
        value.ValueKind is JsonValueKind.String or JsonValueKind.Null
            ? value.Clone()
            : throw new InvalidOperationException("A time is not a string.");

    private const string TimeFormatMessage =
        "A time is an ISO 8601 date and time with a UTC offset, such as 2026-12-06T18:00:00+01:00.";

    // ISO 8601 date and time with a required offset ("+01:00" or "Z").
    private static readonly string[] TimeFormats =
    [
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
    ];

    /// <summary>Reads a JSON string as a time with an offset; null is refused (spec 0008: a time cannot be cleared).</summary>
    private static bool TryParseTime(JsonElement json, out DateTimeOffset time)
    {
        time = default;
        if (json.ValueKind != JsonValueKind.String
            || !DateTimeOffset.TryParseExact(
                json.GetString(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return false;
        }

        // Npgsql writes only UTC offsets.
        time = parsed.ToUniversalTime();
        return true;
    }

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            errors[key] = messages = [];
        }

        messages.Add(message);
    }
}
