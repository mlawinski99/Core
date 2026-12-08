namespace Core.DomainTypes;

// outbox → Kafka only, never handled in-process
public interface IIntegrationEvent : IEvent
{
    string Topic { get; }
    bool IsBlocking => false;
}
