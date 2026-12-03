using System.Collections.Concurrent;
using Core.DomainTypes;

namespace Core.DomainEvents;

internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider)
{
    private static readonly ConcurrentDictionary<Type, DomainEventHandlerWrapper> Wrappers = new();

    public Task Dispatch(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var wrapper = Wrappers.GetOrAdd(domainEvent.GetType(), CreateWrapper);

        return wrapper.Handle(domainEvent, serviceProvider, cancellationToken);
    }

    private static DomainEventHandlerWrapper CreateWrapper(Type eventType) =>
        (DomainEventHandlerWrapper)Activator.CreateInstance(typeof(DomainEventHandlerWrapper<>).MakeGenericType(eventType))!;
}
