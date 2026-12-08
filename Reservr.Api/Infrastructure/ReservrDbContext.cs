using Microsoft.EntityFrameworkCore;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

public sealed class ReservrDbContext : DbContext
{
    public ReservrDbContext(DbContextOptions<ReservrDbContext> options) : base(options)
    {
        // An entity materialized from the database has recorded no change, whatever its constructor did.
        ChangeTracker.Tracked += (_, e) =>
        {
            if (e.FromQuery && e.Entry.Entity is Entity entity)
            {
                entity.ClearDomainEvents();
            }
        };
    }

    public DbSet<Lane> Lanes => Set<Lane>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<LaneBooking> LaneBookings => Set<LaneBooking>();

    public DbSet<LaneOutage> LaneOutages => Set<LaneOutage>();

    /// <summary>
    /// Saves the changes and publishes the domain events the entities recorded through
    /// <c>pg_notify</c> in the same transaction, so a rolled-back change is never announced (ADR 0006).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var entities = ChangeTracker.Entries<Entity>().Select(e => e.Entity).Where(e => e.DomainEvents.Count > 0).ToArray();
        if (entities.Length == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        var payloads = entities.SelectMany(e => e.DomainEvents).Select(LiveQueries.ToPayload).ToArray();

        async Task<int> SaveAndPublishAsync(CancellationToken ct)
        {
            var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
            foreach (var payload in payloads)
            {
                await Database.ExecuteSqlAsync($"SELECT pg_notify({LiveQueries.Channel}, {payload})", ct);
            }

            return saved;
        }

        int saved;
        if (Database.CurrentTransaction is not null)
        {
            // The caller's transaction commits the notifications with the changes.
            saved = await SaveAndPublishAsync(cancellationToken);
        }
        else
        {
            saved = await Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
            {
                await using var transaction = await Database.BeginTransactionAsync(ct);
                var count = await SaveAndPublishAsync(ct);
                await transaction.CommitAsync(ct);
                return count;
            }, cancellationToken);
        }

        foreach (var entity in entities)
        {
            entity.ClearDomainEvents();
        }

        return saved;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Each entity has its own IEntityTypeConfiguration in this folder,
        // so adding an entity does not mean editing this file.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReservrDbContext).Assembly);
    }
}
