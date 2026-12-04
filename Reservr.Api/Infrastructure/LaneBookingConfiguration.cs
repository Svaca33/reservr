using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

internal sealed class LaneBookingConfiguration : IEntityTypeConfiguration<LaneBooking>
{
    /// <summary>
    /// The exclusion constraint that keeps lane bookings on one lane from overlapping, also
    /// under concurrent requests. Lane bookings of cancelled reservations are left out.
    /// EF Core cannot model it, so the migrations create it in SQL.
    /// </summary>
    public const string NoConflictConstraintName = "ex_lane_bookings_no_conflict";

    public void Configure(EntityTypeBuilder<LaneBooking> builder)
    {
        // Europe/Prague offsets are whole hours, so the half-hour grid is the same in UTC.
        builder.ToTable("lane_bookings", t =>
        {
            t.HasCheckConstraint(
                "ck_lane_bookings_length",
                $"\"end\" - start BETWEEN interval '{LaneBooking.MinLength.TotalMinutes} minutes' AND interval '{LaneBooking.MaxLength.TotalMinutes} minutes'");
            t.HasCheckConstraint(
                "ck_lane_bookings_grid",
                $"mod(extract(epoch FROM start), {LaneBooking.Grid.TotalSeconds}) = 0 AND mod(extract(epoch FROM \"end\"), {LaneBooking.Grid.TotalSeconds}) = 0");
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(b => b.ReservationId).HasColumnName("reservation_id");
        builder.Property(b => b.LaneId).HasColumnName("lane_id");
        builder.Property(b => b.Start).HasColumnName("start");
        builder.Property(b => b.End).HasColumnName("end");
        builder.Property(b => b.IsCancelled).HasColumnName("is_cancelled");

        builder.HasOne<Lane>()
            .WithMany()
            .HasForeignKey(b => b.LaneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
