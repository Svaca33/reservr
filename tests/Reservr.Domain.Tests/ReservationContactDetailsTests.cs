namespace Reservr.Domain.Tests;

public class ReservationContactDetailsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 16, 30, 0, TimeSpan.Zero);

    private static Reservation NewReservation()
    {
        var start = Now.AddHours(1);
        var reservation = new Reservation(
            "Jan Novák", "+420 777 123 456", "jan@example.cz", null, [(Guid.NewGuid(), start, start.AddHours(2))], Now);
        reservation.ClearDomainEvents();
        return reservation;
    }

    [Fact]
    public void Corrected_contact_details_are_trimmed_and_stored()
    {
        var reservation = NewReservation();

        reservation.CorrectContactDetails("  Jana ", " 777 000 111 ", " jana@example.cz ");

        Assert.Equal("Jana", reservation.CustomerName);
        Assert.Equal("777 000 111", reservation.CustomerPhone);
        Assert.Equal("jana@example.cz", reservation.CustomerEmail);
    }

    [Fact]
    public void Blank_phone_and_email_are_cleared()
    {
        var reservation = NewReservation();

        reservation.CorrectContactDetails("Jan Novák", "  ", null);

        Assert.Null(reservation.CustomerPhone);
        Assert.Null(reservation.CustomerEmail);
    }

    [Fact]
    public void A_change_records_a_corrected_event()
    {
        var reservation = NewReservation();

        reservation.CorrectContactDetails("Jan Novák", "+420 777 654 321", "jan@example.cz");

        Assert.Equal(new ReservationContactDetailsCorrected(reservation.Id), Assert.Single(reservation.DomainEvents));
    }

    [Fact]
    public void Correcting_to_the_same_values_records_nothing()
    {
        var reservation = NewReservation();

        reservation.CorrectContactDetails("Jan Novák", "+420 777 123 456", "jan@example.cz");

        Assert.Empty(reservation.DomainEvents);
    }

    [Theory]
    [InlineData(null, "+420 777 123 456", "jan@example.cz")]
    [InlineData("   ", "+420 777 123 456", "jan@example.cz")]
    [InlineData("Jan", "volat večer", "jan@example.cz")]
    [InlineData("Jan", "+420 777 123 456", "jan.example.cz")]
    public void Invalid_contact_details_throw_and_change_nothing(string? name, string? phone, string? email)
    {
        var reservation = NewReservation();

        Assert.Throws<ArgumentOutOfRangeException>(() => reservation.CorrectContactDetails(name, phone, email));

        Assert.Equal("Jan Novák", reservation.CustomerName);
        Assert.Empty(reservation.DomainEvents);
    }
}
