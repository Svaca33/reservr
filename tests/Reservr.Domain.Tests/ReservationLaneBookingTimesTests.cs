namespace Reservr.Domain.Tests;

public sealed class ReservationLaneBookingTimesTests
{
    // 18:00 Europe/Prague on 2026-12-06.
    private static readonly DateTimeOffset Six = new(2026, 12, 6, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 16, 30, 0, TimeSpan.Zero);

    private static Reservation NewReservation(params Guid[] laneIds)
    {
        var reservation = new Reservation("Jan Novák", null, null, null, laneIds.Select(l => (l, Six, Six.AddHours(2))), Now);
        reservation.ClearDomainEvents();
        return reservation;
    }

    [Fact]
    public void Changing_only_the_end_keeps_the_start_and_records_the_change()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);

        reservation.ChangeLaneBookingTimes([(lane, null, Six.AddHours(3))], Now);

        var booking = Assert.Single(reservation.LaneBookings);
        Assert.Equal((Six, Six.AddHours(3)), (booking.Start, booking.End));
        Assert.Equal(new ReservationLaneBookingTimesChanged(reservation.Id), Assert.Single(reservation.DomainEvents));
    }

    [Fact]
    public void Changing_nothing_records_nothing()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);

        reservation.ChangeLaneBookingTimes([], Now);
        reservation.ChangeLaneBookingTimes([(lane, Six, Six.AddHours(2))], Now);

        Assert.Empty(reservation.DomainEvents);
    }

    [Fact]
    public void Lane_bookings_not_named_stay_as_they_are()
    {
        var (lane1, lane2) = (Guid.NewGuid(), Guid.NewGuid());
        var reservation = NewReservation(lane1, lane2);

        reservation.ChangeLaneBookingTimes([(lane1, Six.AddHours(1), null)], Now);

        Assert.Equal(
            (Six.AddHours(1), Six.AddHours(2)),
            reservation.LaneBookings.Where(b => b.LaneId == lane1).Select(b => (b.Start, b.End)).Single());
        Assert.Equal(
            (Six, Six.AddHours(2)),
            reservation.LaneBookings.Where(b => b.LaneId == lane2).Select(b => (b.Start, b.End)).Single());
    }

    [Fact]
    public void A_group_moves_by_more_than_its_own_length_in_one_change()
    {
        var (lane1, lane2) = (Guid.NewGuid(), Guid.NewGuid());
        var reservation = NewReservation(lane1, lane2);

        reservation.ChangeLaneBookingTimes([(lane1, Six.AddHours(2), Six.AddHours(4)), (lane2, Six.AddHours(2), Six.AddHours(4))], Now);

        Assert.All(reservation.LaneBookings, b => Assert.Equal(Six.AddHours(2), b.Start));
    }

    [Fact]
    public void A_change_that_leaves_no_shared_time_throws_and_changes_nothing()
    {
        var (lane1, lane2) = (Guid.NewGuid(), Guid.NewGuid());
        var reservation = NewReservation(lane1, lane2);

        Assert.Throws<ArgumentException>(() => reservation.ChangeLaneBookingTimes([(lane1, Six.AddHours(2), Six.AddHours(4))], Now));

        Assert.All(reservation.LaneBookings, b => Assert.Equal(Six, b.Start));
        Assert.Empty(reservation.DomainEvents);
    }

    [Fact]
    public void A_start_that_changes_must_not_be_before_now()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => reservation.ChangeLaneBookingTimes([(lane, Now.AddMinutes(-30), Now.AddHours(2))], Now));
        reservation.ChangeLaneBookingTimes([(lane, Now, Now.AddHours(2))], Now);

        Assert.Equal(Now, reservation.LaneBookings.Single().Start);
    }

    [Fact]
    public void A_start_that_stays_may_be_before_now_and_the_end_is_not_checked_against_now()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);
        var later = Six.AddMinutes(90);

        reservation.ChangeLaneBookingTimes([(lane, Six, Six.AddHours(1))], later);

        Assert.Equal(Six.AddHours(1), reservation.LaneBookings.Single().End);
    }

    [Fact]
    public void A_lane_outside_the_reservation_or_named_twice_throws()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);

        Assert.Throws<ArgumentException>(() => reservation.ChangeLaneBookingTimes([(Guid.NewGuid(), null, Six.AddHours(3))], Now));
        Assert.Throws<ArgumentException>(
            () => reservation.ChangeLaneBookingTimes([(lane, null, Six.AddHours(3)), (lane, null, Six.AddHours(4))], Now));
    }

    [Fact]
    public void Times_off_the_grid_or_of_the_wrong_length_throw_and_change_nothing()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);

        Assert.Throws<ArgumentOutOfRangeException>(() => reservation.ChangeLaneBookingTimes([(lane, Six.AddMinutes(15), null)], Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => reservation.ChangeLaneBookingTimes([(lane, null, Six.AddMinutes(270))], Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => reservation.ChangeLaneBookingTimes([(lane, null, Six.AddMinutes(30))], Now));

        Assert.Equal((Six, Six.AddHours(2)), (reservation.LaneBookings.Single().Start, reservation.LaneBookings.Single().End));
    }

    [Fact]
    public void A_cancelled_reservation_cannot_be_changed()
    {
        var lane = Guid.NewGuid();
        var reservation = NewReservation(lane);
        reservation.Cancel(Now);

        Assert.Throws<InvalidOperationException>(() => reservation.ChangeLaneBookingTimes([(lane, null, Six.AddHours(3))], Now));
    }
}
