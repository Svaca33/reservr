using Reservr.Domain;

namespace Reservr.Domain.Tests;

/// <summary>A lane number is a whole number from 1 to 999 (spec 0002, R2).</summary>
public class LaneNumberRangeTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public void Lane_with_number_at_a_bound_is_created(int number)
    {
        Assert.Equal(number, new Lane(number).Number);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(int.MaxValue)]
    public void Lane_with_number_above_999_throws(int number)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Lane(number));
    }
}
