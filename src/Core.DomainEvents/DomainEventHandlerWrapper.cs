using Core.DomainTypes;
using Microsoft.Extensions.DependencyInjection;

namespace Core.DomainEvents;

internal abstract class DomainEventHandlerWrapper
{
    public abstract Task Handle(
        IDomainEvent domainEvent,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken);
}

internal sealed class DomainEventHandlerWrapper<TEvent> : DomainEventHandlerWrapper
    where TEvent : IDomainEvent
{
    public override async Task Handle(
        IDomainEvent domainEvent,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        // one after another: handlers share the scope's DbContext, which isn't thread-safe
        foreach (var handler in serviceProvider.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.Handle((TEvent)domainEvent, cancellationToken);
        }
    }
}
