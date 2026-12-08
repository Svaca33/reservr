using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

internal sealed class LaneOutageConfiguration : IEntityTypeConfiguration<LaneOutage>
{
    /// <summary>
    /// The exclusion constraint that keeps lane outages of one lane from overlapping, also
    /// under concurrent requests. EF Core cannot model it, so the migrations create it in SQL.
    /// </summary>
    public const string NoOverlapConstraintName = "ex_lane_outages_no_overlap";

    public void Configure(EntityTypeBuilder<LaneOutage> builder)
    {
        // Europe/Prague offsets are whole hours, so the half-hour grid is the same in UTC.
        builder.ToTable("lane_outages", t =>
        {
            t.HasCheckConstraint("ck_lane_outages_end_after_start", "\"end\" > start");
            t.HasCheckConstraint(
                "ck_lane_outages_grid",
                $"mod(extract(epoch FROM start), {LaneBooking.Grid.TotalSeconds}) = 0 AND mod(extract(epoch FROM \"end\"), {LaneBooking.Grid.TotalSeconds}) = 0");
        });
        builder.Ignore(o => o.DomainEvents);
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(o => o.LaneId).HasColumnName("lane_id");
        builder.Property(o => o.Start).HasColumnName("start");
        builder.Property(o => o.End).HasColumnName("end");

        builder.HasOne<Lane>()
            .WithMany()
            .HasForeignKey(o => o.LaneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
