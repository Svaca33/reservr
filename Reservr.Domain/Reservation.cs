namespace Reservr.Domain;

/// <summary>
/// One or more lane bookings created together for one customer. The customer's contact
/// details are stored on the reservation (ADR 0002).
/// </summary>
public sealed class Reservation : Entity
{
    public const int MaxCustomerNameLength = 100;

    public const int MaxCustomerPhoneLength = 30;

    public const int MaxCustomerEmailLength = 254;

    public const int MaxNoteLength = 500;

    private const string PhoneCharacters = "0123456789 +-()";

    private readonly List<LaneBooking> _laneBookings = [];

    public Reservation(
        string? customerName,
        string? customerPhone,
        string? customerEmail,
        string? note,
        IEnumerable<(Guid LaneId, DateTimeOffset Start, DateTimeOffset End)> laneBookings,
        DateTimeOffset now)
    {
        var ranges = laneBookings.ToArray();
        if (ranges.Any(b => b.Start < now))
        {
            throw new ArgumentOutOfRangeException(nameof(laneBookings), "No lane booking starts before now.");
        }

        if (!HaveSharedTime(ranges.Select(b => (b.Start, b.End))))
        {
            throw new ArgumentException("A reservation needs lane bookings that all share at least one instant.", nameof(laneBookings));
        }

        if (ranges.Select(b => b.LaneId).Distinct().Count() != ranges.Length)
        {
            throw new ArgumentException("A lane appears at most once in a reservation.", nameof(laneBookings));
        }

        var name = Normalize(customerName);
        if (!IsValidCustomerName(name))
        {
            throw new ArgumentOutOfRangeException(nameof(customerName), customerName,
                $"A customer name is 1 to {MaxCustomerNameLength} characters after trimming.");
        }

        var phone = Normalize(customerPhone);
        if (!IsValidCustomerPhone(phone))
        {
            throw new ArgumentOutOfRangeException(nameof(customerPhone), customerPhone,
                $"A phone is at most {MaxCustomerPhoneLength} characters of digits, spaces and + - ( ).");
        }

        var email = Normalize(customerEmail);
        if (!IsValidCustomerEmail(email))
        {
            throw new ArgumentOutOfRangeException(nameof(customerEmail), customerEmail,
                $"An email is at most {MaxCustomerEmailLength} characters with exactly one @ between two non-empty parts.");
        }

        var trimmedNote = Normalize(note);
        if (!IsValidNote(trimmedNote))
        {
            throw new ArgumentOutOfRangeException(nameof(note), note, $"A note is at most {MaxNoteLength} characters.");
        }

        Id = Guid.CreateVersion7();
        CustomerName = name!;
        CustomerPhone = phone;
        CustomerEmail = email;
        Note = trimmedNote;
        foreach (var (laneId, start, end) in ranges)
        {
            _laneBookings.Add(new LaneBooking(Id, laneId, start, end));
        }

        Record(new ReservationCreated(Id));
    }

    // For EF Core.
    private Reservation()
    {
        CustomerName = null!;
    }

    public Guid Id { get; private set; }

    public string CustomerName { get; private set; }

    public string? CustomerPhone { get; private set; }

    public string? CustomerEmail { get; private set; }

    public string? Note { get; private set; }

    /// <summary>The lane bookings, in the order they were given.</summary>
    public IReadOnlyList<LaneBooking> LaneBookings => _laneBookings;

    /// <summary>Whether a staff member has cancelled the reservation. A cancelled reservation is kept, but its lane bookings no longer occupy their lanes.</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>The start of the earliest lane booking.</summary>
    public DateTimeOffset Start => _laneBookings.Min(b => b.Start);

    /// <summary>
    /// Whether <see cref="Cancel"/> succeeds at <paramref name="now"/>: the reservation is
    /// already cancelled, or now is before the start of its earliest lane booking. A lane
    /// booking that starts exactly now has started.
    /// </summary>
    public bool CanBeCancelled(DateTimeOffset now) => IsCancelled || now < Start;

    /// <summary>
    /// Cancels the reservation, so that its lane bookings stop occupying their lanes.
    /// Cancelling a cancelled reservation changes nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The earliest lane booking starts at or before <paramref name="now"/>.</exception>
    public void Cancel(DateTimeOffset now)
    {
        if (IsCancelled)
        {
            return;
        }

        if (!CanBeCancelled(now))
        {
            throw new InvalidOperationException("A reservation can be cancelled only before its earliest lane booking starts.");
        }

        IsCancelled = true;
        foreach (var booking in _laneBookings)
        {
            booking.Cancel();
        }

        Record(new ReservationCancelled(Id));
    }

    /// <summary>
    /// Changes the start, the end or both of the named lane bookings, all or nothing, under the rules of
    /// creating a reservation: a start that changes is not before <paramref name="now"/> (a start that stays
    /// may be, and the end is not checked against now), and all lane bookings still share an instant. A
    /// started reservation can be changed too. Records an event only when a time range changes.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reservation is cancelled.</exception>
    /// <exception cref="ArgumentException">A lane is not in the reservation or named twice, or no shared time remains.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A time breaks the rules; nothing changes.</exception>
    public void ChangeLaneBookingTimes(
        IEnumerable<(Guid LaneId, DateTimeOffset? Start, DateTimeOffset? End)> changes, DateTimeOffset now)
    {
        if (IsCancelled)
        {
            throw new InvalidOperationException("A cancelled reservation cannot be changed.");
        }

        var named = changes.ToArray();
        if (named.Select(c => c.LaneId).Distinct().Count() != named.Length)
        {
            throw new ArgumentException("A lane appears at most once in a change.", nameof(changes));
        }

        var resulting = _laneBookings.ToDictionary(b => b.LaneId, b => (b.Start, b.End));
        foreach (var (laneId, start, end) in named)
        {
            if (!resulting.TryGetValue(laneId, out var current))
            {
                throw new ArgumentException("A lane booking of the reservation is named by a lane it has.", nameof(changes));
            }

            if (start is { } newStart && newStart != current.Start && newStart < now)
            {
                throw new ArgumentOutOfRangeException(nameof(changes), start, "A start that changes is not before now.");
            }

            resulting[laneId] = (start?.ToUniversalTime() ?? current.Start, end?.ToUniversalTime() ?? current.End);
        }

        if (!HaveSharedTime(resulting.Values))
        {
            throw new ArgumentException("A reservation needs lane bookings that all share at least one instant.", nameof(changes));
        }

        var moved = _laneBookings.Where(b => resulting[b.LaneId] != (b.Start, b.End)).ToArray();
        foreach (var booking in moved)
        {
            // Validates before anything is stored: a throw leaves earlier lane bookings moved, so check all first.
            LaneBooking.Validate(resulting[booking.LaneId].Start, resulting[booking.LaneId].End);
        }

        foreach (var booking in moved)
        {
            booking.Reschedule(resulting[booking.LaneId].Start, resulting[booking.LaneId].End);
        }

        if (moved.Length > 0)
        {
            Record(new ReservationLaneBookingTimesChanged(Id));
        }
    }

    /// <summary>
    /// Replaces the reservation contact details with the given values, which follow the rules of
    /// creating a reservation. Records an event only when something changes. A cancelled or
    /// started reservation can be corrected too.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value breaks the rules; nothing changes.</exception>
    public void CorrectContactDetails(string? customerName, string? customerPhone, string? customerEmail)
    {
        var name = Normalize(customerName);
        if (!IsValidCustomerName(name))
        {
            throw new ArgumentOutOfRangeException(nameof(customerName), customerName,
                $"A customer name is 1 to {MaxCustomerNameLength} characters after trimming.");
        }

        var phone = Normalize(customerPhone);
        if (!IsValidCustomerPhone(phone))
        {
            throw new ArgumentOutOfRangeException(nameof(customerPhone), customerPhone,
                $"A phone is at most {MaxCustomerPhoneLength} characters of digits, spaces and + - ( ).");
        }

        var email = Normalize(customerEmail);
        if (!IsValidCustomerEmail(email))
        {
            throw new ArgumentOutOfRangeException(nameof(customerEmail), customerEmail,
                $"An email is at most {MaxCustomerEmailLength} characters with exactly one @ between two non-empty parts.");
        }

        if (name == CustomerName && phone == CustomerPhone && email == CustomerEmail)
        {
            return;
        }

        CustomerName = name!;
        CustomerPhone = phone;
        CustomerEmail = email;
        Record(new ReservationContactDetailsCorrected(Id));
    }

    /// <summary>
    /// Replaces the note with the given text, which follows the rules of creating a reservation:
    /// trimmed, null when empty after trimming, at most <see cref="MaxNoteLength"/> characters. Records an
    /// event only when the note changes. A cancelled or started reservation can be changed too.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The note is too long; nothing changes.</exception>
    public void ChangeNote(string? note)
    {
        var trimmed = Normalize(note);
        if (!IsValidNote(trimmed))
        {
            throw new ArgumentOutOfRangeException(nameof(note), note, $"A note is at most {MaxNoteLength} characters.");
        }

        if (trimmed == Note)
        {
            return;
        }

        Note = trimmed;
        Record(new ReservationNoteChanged(Id));
    }

    /// <summary>Trims surrounding white space; text that is empty after trimming counts as not given (null).</summary>
    public static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Whether a <see cref="Normalize">normalized</see> customer name is given and short enough.</summary>
    public static bool IsValidCustomerName(string? name) => name is { Length: >= 1 and <= MaxCustomerNameLength };

    /// <summary>Whether a <see cref="Normalize">normalized</see> phone is not given, or short and made only of digits, spaces and <c>+ - ( )</c>.</summary>
    public static bool IsValidCustomerPhone(string? phone) =>
        phone is null || (phone.Length <= MaxCustomerPhoneLength && phone.All(PhoneCharacters.Contains));

    /// <summary>Whether a <see cref="Normalize">normalized</see> email is not given, or short with exactly one <c>@</c> between two non-empty parts.</summary>
    public static bool IsValidCustomerEmail(string? email) =>
        email is null
        || (email.Length <= MaxCustomerEmailLength
            && email.Count(c => c == '@') == 1
            && email.IndexOf('@') is var at && at > 0 && at < email.Length - 1);

    /// <summary>Whether a <see cref="Normalize">normalized</see> note is not given or short enough.</summary>
    public static bool IsValidNote(string? note) => note is null || note.Length <= MaxNoteLength;

    /// <summary>
    /// Whether there is at least one lane booking and the half-open time ranges [start, end)
    /// all share at least one instant. Time ranges that only touch share none.
    /// </summary>
    public static bool HaveSharedTime(IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> timeRanges)
    {
        var ranges = timeRanges.ToArray();
        return ranges.Length > 0 && ranges.Max(r => r.Start) < ranges.Min(r => r.End);
    }
}
