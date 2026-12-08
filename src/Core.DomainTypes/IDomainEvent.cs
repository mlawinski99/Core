namespace Core.DomainTypes;

// in-process only, never written to the outbox
public interface IDomainEvent : IEvent;
