namespace Reservr.Domain.Tests;

public sealed class LaneOutageTests
{
    private static readonly DateTimeOffset Ten = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rescheduled_lane_outage_keeps_its_id_and_records_the_change()
    {
        var outage = new LaneOutage(Guid.NewGuid(), Ten, Ten.AddHours(4));
        var id = outage.Id;
        outage.ClearDomainEvents();

        outage.Reschedule(Ten.AddHours(2), Ten.AddHours(6));

        Assert.Equal(Ten.AddHours(2), outage.Start);
        Assert.Equal(Ten.AddHours(6), outage.End);
        Assert.Equal(id, outage.Id);
        Assert.Equal(new LaneOutageChanged(id), Assert.Single(outage.DomainEvents));
    }

    [Fact]
    public void Rescheduling_to_the_own_time_range_records_nothing()
    {
        var outage = new LaneOutage(Guid.NewGuid(), Ten, Ten.AddHours(4));
        outage.ClearDomainEvents();

        outage.Reschedule(Ten, Ten.AddHours(4));

        Assert.Empty(outage.DomainEvents);
    }

    [Fact]
    public void Rescheduling_off_the_grid_or_backwards_throws_and_changes_nothing()
    {
        var outage = new LaneOutage(Guid.NewGuid(), Ten, Ten.AddHours(4));

        Assert.Throws<ArgumentOutOfRangeException>(() => outage.Reschedule(Ten.AddMinutes(15), Ten.AddHours(4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => outage.Reschedule(Ten, Ten.AddHours(-1)));
        Assert.Equal(Ten, outage.Start);
        Assert.Equal(Ten.AddHours(4), outage.End);
    }

    [Fact]
    public void Removed_lane_outage_records_the_removal()
    {
        var outage = new LaneOutage(Guid.NewGuid(), Ten, Ten.AddHours(4));
        outage.ClearDomainEvents();

        outage.Remove();

        Assert.Equal(new LaneOutageRemoved(outage.Id), Assert.Single(outage.DomainEvents));
    }
}
