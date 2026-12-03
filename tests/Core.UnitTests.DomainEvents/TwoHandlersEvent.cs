using Core.DomainEvents;
using Core.DomainTypes;

namespace Core.UnitTests.DomainEvents;

public class HandlerCalls
{
    public List<string> Entries { get; } = [];
}

public record TwoHandlersEvent(DateTime OccurredOnUtc) : IDomainEvent;

public class SlowHandler(HandlerCalls calls) : IDomainEventHandler<TwoHandlersEvent>
{
    public async Task Handle(TwoHandlersEvent domainEvent, CancellationToken cancellationToken)
    {
        await Task.Delay(10);
        calls.Entries.Add(nameof(SlowHandler));
    }
}

public class FastHandler(HandlerCalls calls) : IDomainEventHandler<TwoHandlersEvent>
{
    public Task Handle(TwoHandlersEvent domainEvent, CancellationToken cancellationToken)
    {
        calls.Entries.Add(nameof(FastHandler));
        return Task.CompletedTask;
    }
}
