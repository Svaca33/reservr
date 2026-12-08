namespace Reservr.Domain;

/// <summary>A time range [start, end) during which a lane is out of service, typically for a repair.</summary>
public sealed class LaneOutage : Entity
{
    public LaneOutage(Guid laneId, DateTimeOffset start, DateTimeOffset end)
    {
        Validate(start, end);

        Id = Guid.CreateVersion7();
        LaneId = laneId;
        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
        Record(new LaneOutageEntered(Id));
    }

    /// <summary>Moves the lane outage to another time range under the rules of entering one; a time range it already has records nothing.</summary>
    public void Reschedule(DateTimeOffset start, DateTimeOffset end)
    {
        Validate(start, end);

        if (start == Start && end == End)
        {
            return;
        }

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
        Record(new LaneOutageChanged(Id));
    }

    /// <summary>Records that the lane outage is removed; the caller deletes it.</summary>
    public void Remove() => Record(new LaneOutageRemoved(Id));

    private static void Validate(DateTimeOffset start, DateTimeOffset end)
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
