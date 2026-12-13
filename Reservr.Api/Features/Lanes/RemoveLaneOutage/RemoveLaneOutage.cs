using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Reservr.Api.Infrastructure;

namespace Reservr.Api.Features.Lanes.RemoveLaneOutage;

/// <summary>
/// DELETE /lanes/{laneId}/outages/{id}: a staff member removes a lane outage at any time, so its
/// time range is free at once. Removing it again, or a lane outage of another lane, succeeds
/// without effect.
/// </summary>
public sealed class RemoveLaneOutage : IEndpoint
{
    // The routes accept only GUIDs, so any other id finds no endpoint and gets 404.
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("/lanes/{laneId:guid}/outages/{id:guid}", Handle)
            .WithName(nameof(RemoveLaneOutage))
            .WithTags("Lanes");

    public static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid laneId, Guid id, ReservrDbContext db, CancellationToken cancellationToken)
    {
        var laneFound = await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // The lane row is locked, as when a lane outage is changed, so removals and changes of
            // the same lane outage wait for each other and behave as if one came after the other.
            var locked = await db.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM lanes WHERE id = {laneId} FOR UPDATE").ToListAsync(ct);
            if (locked.Count == 0)
            {
                return false;
            }

            var outage = await db.LaneOutages.SingleOrDefaultAsync(o => o.Id == id && o.LaneId == laneId, ct);
            if (outage is not null)
            {
                outage.Remove();
                db.LaneOutages.Remove(outage);
                await db.SaveChangesAsync(ct);
            }

            await transaction.CommitAsync(ct);
            return true;
        }, cancellationToken);

        if (!laneFound)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "No lane has this id.");
        }

        return TypedResults.NoContent();
    }
}
