using Reservr.Domain;

namespace Reservr.Domain.Tests;

public class LaneTests
{
    [Fact]
    public void Lane_with_positive_number_is_created()
    {
        var lane = new Lane(1);

        Assert.Equal(1, lane.Number);
        Assert.NotEqual(Guid.Empty, lane.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Lane_with_non_positive_number_throws(int number)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lane(number));
    }

    [Fact]
    public void Renumbered_lane_keeps_its_id_and_records_the_change()
    {
        var lane = new Lane(1);
        var id = lane.Id;
        lane.ClearDomainEvents();

        lane.Renumber(7);

        Assert.Equal(7, lane.Number);
        Assert.Equal(id, lane.Id);
        Assert.Equal(new LaneRenumbered(id), Assert.Single(lane.DomainEvents));
    }

    [Fact]
    public void Renumbering_to_the_own_number_records_nothing()
    {
        var lane = new Lane(3);
        lane.ClearDomainEvents();

        lane.Renumber(3);

        Assert.Empty(lane.DomainEvents);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void Renumbering_outside_the_range_throws_and_keeps_the_number(int number)
    {
        var lane = new Lane(5);

        Assert.Throws<ArgumentOutOfRangeException>(() => lane.Renumber(number));
        Assert.Equal(5, lane.Number);
    }

    [Fact]
    public void Each_lane_gets_its_own_id()
    {
        Assert.NotEqual(new Lane(1).Id, new Lane(2).Id);
    }
}
