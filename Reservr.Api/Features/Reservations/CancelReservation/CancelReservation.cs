using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;

namespace Reservr.Api.Features.Reservations.CancelReservation;

/// <summary>
/// POST /reservations/{id}/cancellation: a staff member cancels a reservation, so that its
/// lane bookings stop occupying their lanes. The reservation is kept.
/// </summary>
public sealed class CancelReservation : IEndpoint
{
    // The route accepts only a GUID, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("/reservations/{id:guid}/cancellation", Handle)
            .WithName(nameof(CancelReservation))
            .WithTags("Reservations");

    public static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid id, ReservrDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations
            .Include(r => r.LaneBookings)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (reservation is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No reservation has this id.");
        }

        var now = timeProvider.GetUtcNow();
        if (!reservation.CanBeCancelled(now))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The reservation has started: its earliest lane booking starts at or before now.");
        }

        reservation.Cancel(now);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
