using Core.DomainEvents;
using Core.DomainTypes;

namespace Core.UnitTests.DomainEvents;

public record FailingEvent(DateTime OccurredOnUtc) : IDomainEvent;

public class FailingEventHandler : IDomainEventHandler<FailingEvent>
{
    public const string Message = "Handler failed";

    public Task Handle(FailingEvent domainEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);
}
