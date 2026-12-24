using Core.DomainTypes;

namespace Core.DomainEvents;

// runs inside SaveChangesAsync: only change tracked entities; don't save, dispatch or enqueue
public interface IDomainEventHandler<TEvent> where TEvent : IDomainEvent
{
    Task Handle(TEvent domainEvent, CancellationToken cancellationToken);
}