using Core.DomainTypes;

namespace Core.UnitTests.DomainTypes;

public class TestAggregate : AggregateRoot
{
    public void Raise(IEvent @event) => AddEvent(@event);
}

public record TestDomainEvent(DateTime OccurredOnUtc) : IDomainEvent;

public record TestIntegrationEvent(DateTime OccurredOnUtc) : IIntegrationEvent
{
    public string Topic => "test-topic";
}

public record AmbiguousEvent(DateTime OccurredOnUtc) : IDomainEvent, IIntegrationEvent
{
    public string Topic => "test-topic";
}
