using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        // Trimmed text that would be empty is stored as null, so stored text is never empty.
        builder.ToTable("reservations", t =>
        {
            t.HasCheckConstraint("ck_reservations_customer_name_not_empty", "length(customer_name) > 0");
            t.HasCheckConstraint("ck_reservations_customer_phone_not_empty", "length(customer_phone) > 0");
            t.HasCheckConstraint("ck_reservations_customer_email_not_empty", "length(customer_email) > 0");
            t.HasCheckConstraint("ck_reservations_note_not_empty", "length(note) > 0");
        });
        builder.Ignore(r => r.DomainEvents);
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.CustomerName).HasColumnName("customer_name").HasMaxLength(Reservation.MaxCustomerNameLength);
        builder.Property(r => r.CustomerPhone).HasColumnName("customer_phone").HasMaxLength(Reservation.MaxCustomerPhoneLength);
        builder.Property(r => r.CustomerEmail).HasColumnName("customer_email").HasMaxLength(Reservation.MaxCustomerEmailLength);
        builder.Property(r => r.Note).HasColumnName("note").HasMaxLength(Reservation.MaxNoteLength);
        builder.Property(r => r.IsCancelled).HasColumnName("is_cancelled");

        builder.HasMany(r => r.LaneBookings)
            .WithOne()
            .HasForeignKey(b => b.ReservationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.LaneBookings).HasField("_laneBookings");
    }
}
