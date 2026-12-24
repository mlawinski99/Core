namespace Core.DomainTypes;

// outbox → Kafka only, never handled in-process
// needs AddOutbox, without it the event is never published
public interface IIntegrationEvent : IEvent
{
    string Topic { get; }
    bool IsBlocking => false;
}
