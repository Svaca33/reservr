using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;
using Reservr.Domain;

namespace Reservr.Api.Features.Reservations.GetDaySchedule;

/// <summary>
/// GET /day-schedules/{date}: all lanes, the day's opening hours, every reservation that is not
/// cancelled and has a lane booking overlapping the day, and every lane outage overlapping the day. With <c>Accept: text/event-stream</c> it is
/// a live query (ADR 0006): the day schedule at once and again after every change to it.
/// </summary>
public sealed class GetDaySchedule : IEndpoint
{
    /// <summary>The opening hours, for now the same every day: 08:00 to 24:00 Europe/Prague.</summary>
    private static readonly TimeOnly Opens = new(8, 0);

    /// <summary>The domain events that change a day schedule.</summary>
    private static readonly Type[] Concerning = [typeof(LaneCreated), typeof(LaneRenumbered), typeof(LaneOutageEntered), typeof(LaneOutageChanged), typeof(LaneOutageRemoved), typeof(ReservationCreated), typeof(ReservationCancelled), typeof(ReservationLaneBookingTimesChanged), typeof(ReservationContactDetailsCorrected), typeof(ReservationNoteChanged)];

    public sealed record DayScheduleResponse(
        string Date, DateTime OpensAt, DateTime ClosesAt, LaneResponse[] Lanes, ReservationResponse[] Reservations,
        LaneOutageResponse[] Outages);

    public sealed record LaneResponse(Guid Id, int Number);

    public sealed record ReservationResponse(Guid Id, CustomerResponse Customer, string? Note, LaneBookingResponse[] LaneBookings);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneOutageResponse(Guid Id, Guid LaneId, DateTime Start, DateTime End);

    public sealed record CustomerResponse(string Name, string? Phone, string? Email);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneBookingResponse(Guid LaneId, DateTime Start, DateTime End);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/day-schedules/{date}", Handle)
            .WithName(nameof(GetDaySchedule))
            .WithTags("Reservations");

    public static async Task<Results<Ok<DayScheduleResponse>, ServerSentEventsResult<string>, ProblemHttpResult>> Handle(
        string date, HttpRequest request, ReservrDbContext db, LiveQueryStreams streams, CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || !TryGetBounds(day, out var bounds))
        {
            return NotFound();
        }

        if (request.Headers.Accept.Any(a => a is not null && a.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase)))
        {
            return TypedResults.ServerSentEvents(
                streams.Snapshots(ct => QueryAsync(db, day, bounds, ct), Concerning, cancellationToken));
        }

        return TypedResults.Ok(await QueryAsync(db, day, bounds, cancellationToken));
    }

    private static ProblemHttpResult NotFound() =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No such day: write it as yyyy-MM-dd.");

    private static bool TryGetBounds(DateOnly day, out (DateTimeOffset Start, DateTimeOffset End) bounds)
    {
        try
        {
            bounds = (ToUtc(day, TimeOnly.MinValue), ToUtc(day.AddDays(1), TimeOnly.MinValue));
            return true;
        }
        catch (ArgumentException)
        {
            // The first or last day the calendar can write has no day around it to compute with.
            bounds = default;
            return false;
        }
    }

    private static DateTimeOffset ToUtc(DateOnly day, TimeOnly time) =>
        new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time, DateTimeKind.Unspecified), LaneBooking.VenueTimeZone));

    private static async Task<DayScheduleResponse> QueryAsync(
        ReservrDbContext db, DateOnly day, (DateTimeOffset Start, DateTimeOffset End) bounds, CancellationToken cancellationToken)
    {
        var lanes = await db.Lanes
            .AsNoTracking()
            .OrderBy(l => l.Number)
            .Select(l => new LaneResponse(l.Id, l.Number))
            .ToArrayAsync(cancellationToken);
        var numbers = lanes.ToDictionary(l => l.Id, l => l.Number);

        var reservations = await db.Reservations
            .AsNoTracking()
            .Include(r => r.LaneBookings)
            .Where(r => !r.IsCancelled && r.LaneBookings.Any(b => b.Start < bounds.End && b.End > bounds.Start))
            .ToArrayAsync(cancellationToken);

        var ordered = reservations
            .Select(r => (
                Reservation: r,
                Bookings: r.LaneBookings.OrderBy(b => b.Start).ThenBy(b => numbers[b.LaneId]).ToArray()))
            .OrderBy(r => r.Bookings[0].Start)
            .ThenBy(r => numbers[r.Bookings[0].LaneId])
            .Select(r => new ReservationResponse(
                r.Reservation.Id,
                new CustomerResponse(r.Reservation.CustomerName, r.Reservation.CustomerPhone, r.Reservation.CustomerEmail),
                r.Reservation.Note,
                r.Bookings.Select(b => new LaneBookingResponse(b.LaneId, b.Start.UtcDateTime, b.End.UtcDateTime)).ToArray()))
            .ToArray();

        var outages = (await db.LaneOutages
                .AsNoTracking()
                .Where(o => o.Start < bounds.End && o.End > bounds.Start)
                .ToArrayAsync(cancellationToken))
            .OrderBy(o => o.Start)
            .ThenBy(o => numbers.GetValueOrDefault(o.LaneId))
            .Select(o => new LaneOutageResponse(o.Id, o.LaneId, o.Start.UtcDateTime, o.End.UtcDateTime))
            .ToArray();

        return new DayScheduleResponse(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToUtc(day, Opens).UtcDateTime,
            bounds.End.UtcDateTime,
            lanes,
            ordered,
            outages);
    }
}
