using Core.CQRS;
using Core.DomainEvents;
using Core.DomainTypes;

namespace Core.Tests.Shared;

public record CommandDispatchingEvent(DateTime OccurredOnUtc) : IDomainEvent;

// lives here because AddDomainEvents throws for every assembly that contains it
public class CommandDispatchingEventHandler(IRequestDispatcher dispatcher) : IDomainEventHandler<CommandDispatchingEvent>
{
    public IRequestDispatcher Dispatcher { get; } = dispatcher;

    public Task Handle(CommandDispatchingEvent domainEvent, CancellationToken cancellationToken) => Task.CompletedTask;
}
