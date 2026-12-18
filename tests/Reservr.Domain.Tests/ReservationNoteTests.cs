namespace Reservr.Domain.Tests;

public class ReservationNoteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 16, 30, 0, TimeSpan.Zero);

    private static Reservation NewReservation(string? note = null)
    {
        var start = Now.AddHours(1);
        var reservation = new Reservation(
            "Jan Novák", "+420 777 123 456", null, note, [(Guid.NewGuid(), start, start.AddHours(2))], Now);
        reservation.ClearDomainEvents();
        return reservation;
    }

    [Fact]
    public void A_changed_note_is_trimmed_and_replaces_the_old_one()
    {
        var reservation = NewReservation("Narozeniny");

        reservation.ChangeNote("  Firemní akce ");

        Assert.Equal("Firemní akce", reservation.Note);
    }

    [Fact]
    public void A_blank_or_missing_note_clears_it()
    {
        var reservation = NewReservation("Narozeniny");

        reservation.ChangeNote("   ");
        Assert.Null(reservation.Note);

        reservation.ChangeNote("Dort");
        reservation.ChangeNote(null);
        Assert.Null(reservation.Note);
    }

    [Fact]
    public void A_note_has_at_most_500_characters_after_trimming()
    {
        var reservation = NewReservation("Narozeniny");

        reservation.ChangeNote("  " + new string('a', 498) + "  ");
        Assert.Equal(new string('a', 498), reservation.Note);

        Assert.Throws<ArgumentOutOfRangeException>(() => reservation.ChangeNote(new string('a', 501)));
        Assert.Equal(new string('a', 498), reservation.Note);
    }

    [Fact]
    public void A_change_records_a_note_changed_event()
    {
        var reservation = NewReservation("Narozeniny");

        reservation.ChangeNote("Dort");

        Assert.Equal(new ReservationNoteChanged(reservation.Id), Assert.Single(reservation.DomainEvents));
    }

    [Fact]
    public void Changing_to_the_same_note_records_nothing()
    {
        var reservation = NewReservation("Narozeniny");

        reservation.ChangeNote(" Narozeniny ");

        Assert.Empty(reservation.DomainEvents);
    }

    [Fact]
    public void A_cancelled_reservation_keeps_its_cancellation_when_its_note_changes()
    {
        var reservation = NewReservation();
        reservation.Cancel(Now);

        reservation.ChangeNote("Zrušeno kvůli nemoci");

        Assert.Equal("Zrušeno kvůli nemoci", reservation.Note);
        Assert.True(reservation.IsCancelled);
    }
}
