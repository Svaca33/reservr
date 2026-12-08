using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Lanes.EnterLaneOutage;

/// <summary>POST /lanes/{laneId}/outages: a staff member takes a lane out of service for a time range.</summary>
public sealed class EnterLaneOutage : IEndpoint
{
    public sealed record EnterLaneOutageRequest(string? Start, string? End);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneOutageResponse(Guid Id, Guid LaneId, DateTime Start, DateTime End);

    public sealed record LaneBookingConflict(Guid ReservationId, DateTime Start, DateTime End);

    public sealed record LaneOutageConflict(Guid Id, DateTime Start, DateTime End);

    private sealed record Conflicts(LaneBookingConflict[] LaneBookings, LaneOutageConflict[] LaneOutages)
    {
        public bool Any => LaneBookings.Length > 0 || LaneOutages.Length > 0;
    }

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/lanes/{laneId:guid}/outages", Handle)
            .WithName(nameof(EnterLaneOutage))
            .WithTags("Lanes");

    public static async Task<Results<Created<LaneOutageResponse>, ValidationProblem, ProblemHttpResult>> Handle(
        Guid laneId, EnterLaneOutageRequest request, ReservrDbContext db, CancellationToken cancellationToken)
    {
        if (!await db.Lanes.AsNoTracking().AnyAsync(l => l.Id == laneId, cancellationToken))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No lane has this id.");
        }

        var errors = new Dictionary<string, string[]>();
        var hasStart = TryParseTime(request.Start, out var start);
        var hasEnd = TryParseTime(request.End, out var end);
        if (!hasStart)
        {
            errors["start"] = [TimeFormatMessage];
        }
        else if (!LaneBooking.IsOnGrid(start))
        {
            errors["start"] = ["A lane outage starts on a whole or half hour."];
        }

        if (!hasEnd)
        {
            errors["end"] = [TimeFormatMessage];
        }
        else if (!LaneBooking.IsOnGrid(end))
        {
            errors["end"] = ["A lane outage ends on a whole or half hour."];
        }
        else if (hasStart && end <= start)
        {
            errors["end"] = ["A lane outage ends after it starts."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var outage = new LaneOutage(laneId, start, end);

        var conflicts = await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // The lane row is locked, as when a reservation is created, so a lane outage and a
            // lane booking for the same lane wait for each other: no constraint spans both tables.
            await db.Database.ExecuteSqlAsync($"SELECT id FROM lanes WHERE id = {laneId} FOR UPDATE", ct);

            var found = await FindConflictsAsync(db, outage, ct);
            if (found.Any)
            {
                return found;
            }

            db.LaneOutages.Add(outage);
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return null;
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
                return await FindConflictsAsync(db, outage, ct);
            }
        }, cancellationToken);

        if (conflicts is not null)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The lane is booked or already out of service for part of the time range.",
                extensions: new Dictionary<string, object?>
                {
                    ["laneBookings"] = conflicts.LaneBookings,
                    ["laneOutages"] = conflicts.LaneOutages,
                });
        }

        return TypedResults.Created(
            $"/lanes/{laneId}/outages/{outage.Id}",
            new LaneOutageResponse(outage.Id, laneId, outage.Start.UtcDateTime, outage.End.UtcDateTime));
    }

    /// <summary>The lane bookings of reservations that are not cancelled and the lane outages of the lane that overlap <paramref name="outage"/>, each ordered by start.</summary>
    private static async Task<Conflicts> FindConflictsAsync(
        ReservrDbContext db, LaneOutage outage, CancellationToken cancellationToken)
    {
        var laneBookings = await db.LaneBookings
            .AsNoTracking()
            .Where(b => !b.IsCancelled && b.LaneId == outage.LaneId && b.Start < outage.End && b.End > outage.Start)
            .OrderBy(b => b.Start)
            .Select(b => new { b.ReservationId, b.Start, b.End })
            .ToListAsync(cancellationToken);
        var laneOutages = await db.LaneOutages
            .AsNoTracking()
            .Where(o => o.LaneId == outage.LaneId && o.Start < outage.End && o.End > outage.Start)
            .OrderBy(o => o.Start)
            .Select(o => new { o.Id, o.Start, o.End })
            .ToListAsync(cancellationToken);

        return new Conflicts(
            laneBookings.Select(b => new LaneBookingConflict(b.ReservationId, b.Start.UtcDateTime, b.End.UtcDateTime)).ToArray(),
            laneOutages.Select(o => new LaneOutageConflict(o.Id, o.Start.UtcDateTime, o.End.UtcDateTime)).ToArray());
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

    private static bool TryParseTime(string? value, out DateTimeOffset time)
    {
        time = default;
        return value is not null
            && DateTimeOffset.TryParseExact(
                value, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out time);
    }
}
