using Core.DomainTypes;

namespace Core.IntegrationTests.Shared.Infrastructure.TestEntities;

public class TestEntity : AggregateRoot
{
    public string Name { get; set; } = string.Empty;

    public void RaiseCreatedEvent(DateTime nowUtc) => AddEvent(new TestEntityCreatedEvent(Id, nowUtc));

    public void RaiseBlockingEvent(DateTime nowUtc) => AddEvent(new TestEntityBlockingEvent(Id, nowUtc));

    public void RaiseRenamedEvent(DateTime nowUtc) => AddEvent(new TestEntityRenamedEvent(Id, nowUtc));

    public void RaiseEventWithTopic(DateTime nowUtc, string topic) => AddEvent(new TestEntityTopicEvent(Id, nowUtc, topic));

    public void RaiseDomainEvent(IDomainEvent domainEvent) => AddEvent(domainEvent);
}

public record TestEntityCreatedEvent(Guid AggregateId, DateTime OccurredOnUtc) : IIntegrationEvent
{
    public const string TopicName = "test-entity.created";

    public string Topic => TopicName;
}

public record TestEntityBlockingEvent(Guid AggregateId, DateTime OccurredOnUtc) : IIntegrationEvent
{
    public string Topic => "test-entity.blocking";
    public bool IsBlocking => true;
}

public record TestEntityTopicEvent(Guid AggregateId, DateTime OccurredOnUtc, string Topic) : IIntegrationEvent;

public record TestEntityRenamedEvent(Guid AggregateId, DateTime OccurredOnUtc) : IDomainEvent;
