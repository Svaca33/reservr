namespace Reservr.Domain;

/// <summary>One lane booked for one time range [start, end) within a reservation.</summary>
public sealed class LaneBooking
{
    /// <summary>The shortest lane booking, in elapsed time.</summary>
    public static readonly TimeSpan MinLength = TimeSpan.FromMinutes(60);

    /// <summary>The longest lane booking, in elapsed time.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(240);

    /// <summary>Lane bookings start and end on this grid of the venue's local time.</summary>
    public static readonly TimeSpan Grid = TimeSpan.FromMinutes(30);

    /// <summary>The venue's time zone, in which the grid is checked.</summary>
    public static readonly TimeZoneInfo VenueTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");

    internal LaneBooking(Guid reservationId, Guid laneId, DateTimeOffset start, DateTimeOffset end)
    {
        Validate(start, end);

        Id = Guid.CreateVersion7();
        ReservationId = reservationId;
        LaneId = laneId;
        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    // For EF Core.
    private LaneBooking()
    {
    }

    public Guid Id { get; private set; }

    public Guid ReservationId { get; private set; }

    public Guid LaneId { get; private set; }

    /// <summary>The start of the time range, in UTC.</summary>
    public DateTimeOffset Start { get; private set; }

    /// <summary>The end of the time range (not included), in UTC.</summary>
    public DateTimeOffset End { get; private set; }

    /// <summary>
    /// Whether the reservation of this lane booking is cancelled, so that it no longer
    /// occupies its lane. Kept on the lane booking because the database constraint that
    /// prevents conflicts can only look at the lane booking's own row.
    /// </summary>
    public bool IsCancelled { get; private set; }

    internal void Cancel() => IsCancelled = true;

    /// <summary>Moves the lane booking to another time range under the rules of creating one.</summary>
    internal void Reschedule(DateTimeOffset start, DateTimeOffset end)
    {
        Validate(start, end);
        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    internal static void Validate(DateTimeOffset start, DateTimeOffset end)
    {
        if (!IsOnGrid(start))
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "A lane booking starts on a whole or half hour.");
        }

        if (!IsOnGrid(end))
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "A lane booking ends on a whole or half hour.");
        }

        if (!IsAllowedLength(start, end))
        {
            throw new ArgumentOutOfRangeException(nameof(end), end,
                $"A lane booking lasts from {MinLength.TotalMinutes} to {MaxLength.TotalMinutes} minutes.");
        }
    }

    /// <summary>Whether <paramref name="time"/> is on a whole or half hour of the venue's local time.</summary>
    public static bool IsOnGrid(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, VenueTimeZone).DateTime.TimeOfDay.Ticks % Grid.Ticks == 0;

    /// <summary>
    /// Whether the elapsed time from <paramref name="start"/> to <paramref name="end"/> is an
    /// allowed length. Elapsed time, not the wall clock, counts on days the clocks change.
    /// </summary>
    public static bool IsAllowedLength(DateTimeOffset start, DateTimeOffset end) =>
        end - start is var length && length >= MinLength && length <= MaxLength;
}
