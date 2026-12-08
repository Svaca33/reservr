using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Reservations.CreateReservation;

/// <summary>POST /reservations: a staff member creates a reservation of one or more lane bookings for a customer.</summary>
public sealed class CreateReservation : IEndpoint
{
    public sealed record CreateReservationRequest(CustomerRequest? Customer, string? Note, LaneBookingRequest?[]? LaneBookings);

    public sealed record CustomerRequest(string? Name, string? Phone, string? Email);

    public sealed record LaneBookingRequest(Guid? LaneId, string? Start, string? End);

    public sealed record ReservationResponse(Guid Id, CustomerResponse Customer, string? Note, LaneBookingResponse[] LaneBookings);

    public sealed record CustomerResponse(string Name, string? Phone, string? Email);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneBookingResponse(Guid LaneId, DateTime Start, DateTime End);

    public sealed record LaneOutageResponse(Guid Id, Guid LaneId, DateTime Start, DateTime End);

    private sealed record Obstacles(LaneBookingResponse[] Conflicts, LaneOutageResponse[] Outages)
    {
        public static readonly Obstacles None = new([], []);

        public bool Any => Conflicts.Length > 0 || Outages.Length > 0;
    }

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/reservations", Handle)
            .WithName(nameof(CreateReservation))
            .WithTags("Reservations");

    public static async Task<Results<Created<ReservationResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        CreateReservationRequest request, ReservrDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (IsMalformed(request))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The request is malformed: customer, laneBookings and each lane booking's laneId, start and end are required.");
        }

        var now = timeProvider.GetUtcNow();
        var requestedLaneIds = request.LaneBookings!.Select(b => b!.LaneId!.Value).Distinct().ToArray();
        var existingLaneIds = (await db.Lanes
                .AsNoTracking()
                .Where(l => requestedLaneIds.Contains(l.Id))
                .Select(l => l.Id)
                .ToArrayAsync(cancellationToken))
            .ToHashSet();

        var errors = new Dictionary<string, List<string>>();
        ValidateCustomerAndNote(request, errors);
        var bookings = ValidateLaneBookings(request.LaneBookings!, existingLaneIds, now, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
        }

        var reservation = new Reservation(request.Customer!.Name!, request.Customer.Phone, request.Customer.Email, request.Note, bookings, now);

        var obstacles = await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Lanes are locked in id order, so concurrent requests for the same lanes wait
            // for each other in any order of the request instead of deadlocking.
            var laneIds = reservation.LaneBookings.Select(b => b.LaneId).ToArray();
            await db.Database.ExecuteSqlAsync(
                $"SELECT id FROM lanes WHERE id = ANY({laneIds}) ORDER BY id FOR UPDATE", ct);

            var found = await FindObstaclesAsync(db, reservation, ct);
            if (found.Any)
            {
                return found;
            }

            db.Reservations.Add(reservation);
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return Obstacles.None;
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
                return await FindObstaclesAsync(db, reservation, ct);
            }
        }, cancellationToken);

        if (obstacles.Any)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A lane is already booked or out of service for part of the requested time.",
                extensions: new Dictionary<string, object?>
                {
                    ["conflicts"] = obstacles.Conflicts,
                    ["outages"] = obstacles.Outages,
                });
        }

        return TypedResults.Created($"/reservations/{reservation.Id}", ToResponse(reservation));
    }

    private static void ValidateCustomerAndNote(CreateReservationRequest request, Dictionary<string, List<string>> errors)
    {
        var customer = request.Customer!;
        if (!Reservation.IsValidCustomerName(Reservation.Normalize(customer.Name)))
        {
            AddError(errors, "customer.name", $"The customer's name is required, at most {Reservation.MaxCustomerNameLength} characters.");
        }

        if (!Reservation.IsValidCustomerPhone(Reservation.Normalize(customer.Phone)))
        {
            AddError(errors, "customer.phone",
                $"A phone is at most {Reservation.MaxCustomerPhoneLength} characters of digits, spaces and + - ( ).");
        }

        if (!Reservation.IsValidCustomerEmail(Reservation.Normalize(customer.Email)))
        {
            AddError(errors, "customer.email",
                $"An email is at most {Reservation.MaxCustomerEmailLength} characters with exactly one @ between two non-empty parts.");
        }

        if (!Reservation.IsValidNote(Reservation.Normalize(request.Note)))
        {
            AddError(errors, "note", $"A note is at most {Reservation.MaxNoteLength} characters.");
        }
    }

    /// <summary>Validates the lane bookings and returns them with the times that could be read.</summary>
    private static (Guid LaneId, DateTimeOffset Start, DateTimeOffset End)[] ValidateLaneBookings(
        LaneBookingRequest?[] requested,
        HashSet<Guid> existingLaneIds,
        DateTimeOffset now,
        Dictionary<string, List<string>> errors)
    {
        // A check is skipped only when it cannot be evaluated (spec 0001, R8): a time without
        // an offset reports only its own error, and an end at or before the start only on end.
        var bookings = new (Guid LaneId, DateTimeOffset Start, DateTimeOffset End)[requested.Length];
        var allTimeRangesValid = true;
        var seenLanes = new HashSet<Guid>();
        for (var i = 0; i < requested.Length; i++)
        {
            var booking = requested[i]!;
            var laneId = booking.LaneId!.Value;
            if (!existingLaneIds.Contains(laneId))
            {
                AddError(errors, $"laneBookings[{i}].laneId", "No lane has this id.");
            }

            if (!seenLanes.Add(laneId))
            {
                AddError(errors, $"laneBookings[{i}].laneId", "A lane appears at most once in a reservation.");
            }

            var hasStart = TryParseTime(booking.Start!, out var start);
            var hasEnd = TryParseTime(booking.End!, out var end);
            if (!hasStart)
            {
                AddError(errors, $"laneBookings[{i}].start", TimeFormatMessage);
            }
            else
            {
                if (!LaneBooking.IsOnGrid(start))
                {
                    AddError(errors, $"laneBookings[{i}].start", "A lane booking starts on a whole or half hour.");
                }

                if (start < now)
                {
                    AddError(errors, $"laneBookings[{i}].start", "A lane booking does not start in the past.");
                }
            }

            if (!hasEnd)
            {
                AddError(errors, $"laneBookings[{i}].end", TimeFormatMessage);
            }
            else if (!LaneBooking.IsOnGrid(end))
            {
                AddError(errors, $"laneBookings[{i}].end", "A lane booking ends on a whole or half hour.");
            }

            if (hasStart && hasEnd && end <= start)
            {
                AddError(errors, $"laneBookings[{i}].end", "A lane booking ends after it starts.");
            }
            else if (hasStart && hasEnd && !LaneBooking.IsAllowedLength(start, end))
            {
                AddError(errors, $"laneBookings[{i}].end",
                    $"A lane booking lasts from {LaneBooking.MinLength.TotalMinutes} to {LaneBooking.MaxLength.TotalMinutes} minutes.");
            }

            allTimeRangesValid &= hasStart && hasEnd && end > start;
            bookings[i] = (laneId, start, end);
        }

        if (bookings.Length == 0)
        {
            AddError(errors, "laneBookings", "A reservation has at least one lane booking.");
        }
        else if (allTimeRangesValid && !Reservation.HaveSharedTime(bookings.Select(b => (b.Start, b.End))))
        {
            AddError(errors, "laneBookings", "All lane bookings must share at least one instant.");
        }

        return bookings;
    }

    private static async Task<Obstacles> FindObstaclesAsync(
        ReservrDbContext db, Reservation reservation, CancellationToken cancellationToken) =>
        new(await FindConflictsAsync(db, reservation, cancellationToken),
            await FindOutagesAsync(db, reservation, cancellationToken));

    /// <summary>The lane outages that a lane booking of <paramref name="reservation"/> overlaps, ordered by the position of their lane in the request, then by start.</summary>
    private static async Task<LaneOutageResponse[]> FindOutagesAsync(
        ReservrDbContext db, Reservation reservation, CancellationToken cancellationToken)
    {
        var laneIds = reservation.LaneBookings.Select(b => b.LaneId).ToArray();
        var from = reservation.LaneBookings.Min(b => b.Start);
        var to = reservation.LaneBookings.Max(b => b.End);
        var stored = await db.LaneOutages
            .AsNoTracking()
            .Where(o => laneIds.Contains(o.LaneId) && o.Start < to && o.End > from)
            .ToListAsync(cancellationToken);

        return reservation.LaneBookings
            .SelectMany(b => stored
                .Where(o => o.LaneId == b.LaneId && o.Start < b.End && o.End > b.Start)
                .OrderBy(o => o.Start))
            .Select(o => new LaneOutageResponse(o.Id, o.LaneId, o.Start.UtcDateTime, o.End.UtcDateTime))
            .ToArray();
    }

    /// <summary>The lane bookings of <paramref name="reservation"/> that overlap a stored lane booking on the same lane, in the order of the request. Lane bookings of cancelled reservations no longer occupy their lanes and are left out.</summary>
    private static async Task<LaneBookingResponse[]> FindConflictsAsync(
        ReservrDbContext db, Reservation reservation, CancellationToken cancellationToken)
    {
        var laneIds = reservation.LaneBookings.Select(b => b.LaneId).ToArray();
        var from = reservation.LaneBookings.Min(b => b.Start);
        var to = reservation.LaneBookings.Max(b => b.End);
        var stored = await db.LaneBookings
            .AsNoTracking()
            .Where(b => !b.IsCancelled && laneIds.Contains(b.LaneId) && b.Start < to && b.End > from)
            .Select(b => new { b.LaneId, b.Start, b.End })
            .ToListAsync(cancellationToken);

        return reservation.LaneBookings
            .Where(b => stored.Any(s => s.LaneId == b.LaneId && s.Start < b.End && s.End > b.Start))
            .Select(ToResponse)
            .ToArray();
    }

    /// <summary>
    /// Whether a required field is missing or null (spec 0001, R10). A missing or null
    /// customer name is a validation error instead. Values that cannot be read as their
    /// type are refused by the framework before the handler runs.
    /// </summary>
    private static bool IsMalformed(CreateReservationRequest request) =>
        request.Customer is null
        || request.LaneBookings is null
        || request.LaneBookings.Any(b => b?.LaneId is null || b.Start is null || b.End is null);

    private const string TimeFormatMessage =
        "A time is an ISO 8601 date and time with a UTC offset, such as 2026-12-05T18:00:00+01:00.";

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

    private static bool TryParseTime(string value, out DateTimeOffset time) =>
        DateTimeOffset.TryParseExact(
            value, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out time);

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            errors[key] = messages = [];
        }

        messages.Add(message);
    }

    private static ReservationResponse ToResponse(Reservation reservation) =>
        new(
            reservation.Id,
            new CustomerResponse(reservation.CustomerName, reservation.CustomerPhone, reservation.CustomerEmail),
            reservation.Note,
            reservation.LaneBookings.Select(ToResponse).ToArray());

    private static LaneBookingResponse ToResponse(LaneBooking booking) =>
        new(booking.LaneId, booking.Start.UtcDateTime, booking.End.UtcDateTime);
}
