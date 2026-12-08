namespace Core.DomainTypes;

public abstract class AggregateRoot : Entity
{
    private readonly List<IEvent> _events = [];

    public IReadOnlyCollection<IEvent> Events => _events.AsReadOnly();

    protected void AddEvent(IEvent @event)
    {
        // each event has exactly one destination
        if (@event is IDomainEvent and IIntegrationEvent)
            throw new InvalidOperationException(
                $"{@event.GetType().FullName} implements both {nameof(IDomainEvent)} and {nameof(IIntegrationEvent)}");

        _events.Add(@event);
    }

    public void ClearEvents<TEvent>() where TEvent : IEvent => _events.RemoveAll(e => e is TEvent);
}
