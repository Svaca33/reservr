using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Lanes.ChangeLaneOutage;

/// <summary>
/// PATCH /lanes/{laneId}/outages/{id}: a staff member moves the start, the end or both of a lane
/// outage, under the rules of entering one, with JSON Merge Patch semantics (ADR 0007). The lane
/// outage's own former time range does not count as an overlap.
/// </summary>
public sealed class ChangeLaneOutage : IEndpoint
{
    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneOutageResponse(Guid Id, Guid LaneId, DateTime Start, DateTime End);

    public sealed record LaneBookingConflict(Guid ReservationId, DateTime Start, DateTime End);

    public sealed record LaneOutageConflict(Guid Id, DateTime Start, DateTime End);

    private sealed record Conflicts(LaneBookingConflict[] LaneBookings, LaneOutageConflict[] LaneOutages)
    {
        public bool Any => LaneBookings.Length > 0 || LaneOutages.Length > 0;
    }

    private abstract record Outcome;

    private sealed record NotFound : Outcome;

    private sealed record Invalid(Dictionary<string, string[]> Errors) : Outcome;

    private sealed record Overlap(Conflicts Conflicts) : Outcome;

    private sealed record Changed(LaneOutage Outage) : Outcome;

    // The routes accept only GUIDs, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("/lanes/{laneId:guid}/outages/{id:guid}", Handle)
            .WithName(nameof(ChangeLaneOutage))
            .WithTags("Lanes");

    public static async Task<Results<Ok<LaneOutageResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        Guid laneId, Guid id, HttpRequest request, ReservrDbContext db, CancellationToken cancellationToken)
    {
        Dictionary<string, JsonElement> fields;
        try
        {
            fields = await ReadFieldsAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is malformed: send a JSON object.");
        }

        var outcome = await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // The lane row is locked, as when a reservation or a lane outage is created, so they
            // wait for each other: no constraint spans lane bookings and lane outages.
            var locked = await db.Database.ExecuteSqlAsync($"SELECT id FROM lanes WHERE id = {laneId} FOR UPDATE", ct);
            if (locked == 0)
            {
                return new NotFound();
            }

            var outage = await db.LaneOutages.SingleOrDefaultAsync(o => o.Id == id && o.LaneId == laneId, ct);
            if (outage is null)
            {
                return new NotFound();
            }

            var errors = new Dictionary<string, string[]>();
            var start = outage.Start;
            var end = outage.End;
            foreach (var (key, value) in fields)
            {
                switch (key)
                {
                    case "start":
                        if (!TryParseTime(value, out start))
                        {
                            errors[key] = [TimeFormatMessage];
                        }
                        else if (!LaneBooking.IsOnGrid(start))
                        {
                            errors[key] = ["A lane outage starts on a whole or half hour."];
                        }

                        break;
                    case "end":
                        if (!TryParseTime(value, out end))
                        {
                            errors[key] = [TimeFormatMessage];
                        }
                        else if (!LaneBooking.IsOnGrid(end))
                        {
                            errors[key] = ["A lane outage ends on a whole or half hour."];
                        }

                        break;
                    default:
                        errors[key] = ["Only the start and the end of a lane outage can be changed."];
                        break;
                }
            }

            if (errors.Count == 0 && end <= start)
            {
                errors["end"] = ["A lane outage ends after it starts."];
            }

            if (errors.Count > 0)
            {
                return (Outcome)new Invalid(errors);
            }

            var found = await FindConflictsAsync(db, outage, start, end, ct);
            if (found.Any)
            {
                return new Overlap(found);
            }

            outage.Reschedule(start, end);
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return new Changed(outage);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                               {
                                                   SqlState: PostgresErrorCodes.ExclusionViolation,
                                                   ConstraintName: LaneOutageConfiguration.NoOverlapConstraintName,
                                               })
            {
                // The exclusion constraint, not the lookup above, is what guarantees no overlap.
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return new Overlap(await FindConflictsAsync(db, outage, start, end, ct));
            }
        }, cancellationToken);

        switch (outcome)
        {
            case Invalid invalid:
                return TypedResults.ValidationProblem(invalid.Errors);
            case Overlap overlap:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "The lane is booked or already out of service for part of the time range.",
                    extensions: new Dictionary<string, object?>
                    {
                        ["laneBookings"] = overlap.Conflicts.LaneBookings,
                        ["laneOutages"] = overlap.Conflicts.LaneOutages,
                    });
            case Changed changed:
                var o = changed.Outage;
                return TypedResults.Ok(new LaneOutageResponse(o.Id, o.LaneId, o.Start.UtcDateTime, o.End.UtcDateTime));
            default:
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status404NotFound, title: "No lane outage of this lane has this id.");
        }
    }

    /// <summary>
    /// The lane bookings of reservations that are not cancelled and the other lane outages of the
    /// lane that overlap the new time range, each ordered by start.
    /// </summary>
    private static async Task<Conflicts> FindConflictsAsync(
        ReservrDbContext db, LaneOutage outage, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var laneId = outage.LaneId;
        var id = outage.Id;
        var laneBookings = await db.LaneBookings
            .AsNoTracking()
            .Where(b => !b.IsCancelled && b.LaneId == laneId && b.Start < end && b.End > start)
            .OrderBy(b => b.Start)
            .Select(b => new { b.ReservationId, b.Start, b.End })
            .ToListAsync(cancellationToken);
        var laneOutages = await db.LaneOutages
            .AsNoTracking()
            .Where(o => o.LaneId == laneId && o.Id != id && o.Start < end && o.End > start)
            .OrderBy(o => o.Start)
            .Select(o => new { o.Id, o.Start, o.End })
            .ToListAsync(cancellationToken);

        return new Conflicts(
            laneBookings.Select(b => new LaneBookingConflict(b.ReservationId, b.Start.UtcDateTime, b.End.UtcDateTime)).ToArray(),
            laneOutages.Select(o => new LaneOutageConflict(o.Id, o.Start.UtcDateTime, o.End.UtcDateTime)).ToArray());
    }

    private static async Task<Dictionary<string, JsonElement>> ReadFieldsAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("The body is not a JSON object.");
        }

        var fields = new Dictionary<string, JsonElement>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            fields[property.Name] = property.Value.Clone();
        }

        return fields;
    }

    private const string TimeFormatMessage =
        "A time is an ISO 8601 date and time with a UTC offset, such as 2026-12-12T10:00:00+01:00.";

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

    /// <summary>Reads a JSON string as a time with an offset; null and other kinds are refused.</summary>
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
}
