using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;

namespace Reservr.Api.Features.Reservations.GetReservation;

/// <summary>
/// GET /reservations/{id}: the detail of one reservation, cancelled or not, with its reservation
/// contact details, note and every lane booking with its lane's number. Not live (opts out of ADR 0006).
/// </summary>
public sealed class GetReservation : IEndpoint
{
    public sealed record ReservationResponse(
        Guid Id, CustomerResponse Customer, string? Note, bool IsCancelled, LaneBookingResponse[] LaneBookings);

    public sealed record CustomerResponse(string Name, string? Phone, string? Email);

    /// <summary>Times are UTC <see cref="DateTime"/>s, so they are written with <c>Z</c>.</summary>
    public sealed record LaneBookingResponse(Guid LaneId, int LaneNumber, DateTime Start, DateTime End);

    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("/reservations/{id:guid}", Handle)
            .WithName(nameof(GetReservation))
            .WithTags("Reservations");

    public static async Task<Results<Ok<ReservationResponse>, ProblemHttpResult>> Handle(
        Guid id, ReservrDbContext db, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new
            {
                r.Id,
                r.CustomerName,
                r.CustomerPhone,
                r.CustomerEmail,
                r.Note,
                r.IsCancelled,
                LaneBookings = r.LaneBookings
                    .Join(db.Lanes, b => b.LaneId, l => l.Id, (b, l) => new { b.LaneId, LaneNumber = l.Number, b.Start, b.End })
                    .OrderBy(b => b.Start)
                    .ThenBy(b => b.LaneNumber)
                    .ToArray(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (reservation is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No reservation has this id.");
        }

        return TypedResults.Ok(new ReservationResponse(
            reservation.Id,
            new CustomerResponse(reservation.CustomerName, reservation.CustomerPhone, reservation.CustomerEmail),
            reservation.Note,
            reservation.IsCancelled,
            reservation.LaneBookings
                .Select(b => new LaneBookingResponse(b.LaneId, b.LaneNumber, b.Start.UtcDateTime, b.End.UtcDateTime))
                .ToArray()));
    }
}
