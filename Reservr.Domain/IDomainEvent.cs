namespace Reservr.Domain;

/// <summary>Something that happened to an entity, recorded when the change happens (ADR 0006).</summary>
public interface IDomainEvent
{
    /// <summary>The id of the entity the event is about.</summary>
    Guid EntityId { get; }
}

/// <summary>A lane was created.</summary>
public sealed record LaneCreated(Guid LaneId) : IDomainEvent
{
    public Guid EntityId => LaneId;
}

/// <summary>A lane got another number.</summary>
public sealed record LaneRenumbered(Guid LaneId) : IDomainEvent
{
    public Guid EntityId => LaneId;
}

/// <summary>A reservation was created.</summary>
public sealed record ReservationCreated(Guid ReservationId) : IDomainEvent
{
    public Guid EntityId => ReservationId;
}

/// <summary>A reservation was cancelled.</summary>
public sealed record ReservationCancelled(Guid ReservationId) : IDomainEvent
{
    public Guid EntityId => ReservationId;
}

/// <summary>The start or end of one or more lane bookings of a reservation changed.</summary>
public sealed record ReservationLaneBookingTimesChanged(Guid ReservationId) : IDomainEvent
{
    public Guid EntityId => ReservationId;
}

/// <summary>The contact details of a reservation were corrected.</summary>
public sealed record ReservationContactDetailsCorrected(Guid ReservationId) : IDomainEvent
{
    public Guid EntityId => ReservationId;
}

/// <summary>The note of a reservation was changed.</summary>
public sealed record ReservationNoteChanged(Guid ReservationId) : IDomainEvent
{
    public Guid EntityId => ReservationId;
}

/// <summary>A lane outage was entered.</summary>
public sealed record LaneOutageEntered(Guid LaneOutageId) : IDomainEvent
{
    public Guid EntityId => LaneOutageId;
}

/// <summary>The time range of a lane outage was changed.</summary>
public sealed record LaneOutageChanged(Guid LaneOutageId) : IDomainEvent
{
    public Guid EntityId => LaneOutageId;
}

/// <summary>A lane outage was removed.</summary>
public sealed record LaneOutageRemoved(Guid LaneOutageId) : IDomainEvent
{
    public Guid EntityId => LaneOutageId;
}
