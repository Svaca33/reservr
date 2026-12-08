namespace Reservr.Domain;

/// <summary>A time range [start, end) during which a lane is out of service, typically for a repair.</summary>
public sealed class LaneOutage : Entity
{
    public LaneOutage(Guid laneId, DateTimeOffset start, DateTimeOffset end)
    {
        if (!LaneBooking.IsOnGrid(start))
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "A lane outage starts on a whole or half hour.");
        }

        if (!LaneBooking.IsOnGrid(end))
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "A lane outage ends on a whole or half hour.");
        }

        if (end <= start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "A lane outage ends after it starts.");
        }

        Id = Guid.CreateVersion7();
        LaneId = laneId;
        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
        Record(new LaneOutageEntered(Id));
    }

    // For EF Core.
    private LaneOutage()
    {
    }

    public Guid Id { get; private set; }

    public Guid LaneId { get; private set; }

    /// <summary>The start of the time range, in UTC.</summary>
    public DateTimeOffset Start { get; private set; }

    /// <summary>The end of the time range (not included), in UTC.</summary>
    public DateTimeOffset End { get; private set; }
}
