namespace Reservr.Domain;

/// <summary>An entity that records <see cref="IDomainEvent"/>s until they are published on save.</summary>
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>The events recorded since the entity was created or last saved.</summary>
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Record(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
