using Core.DomainEvents;
using Core.DomainTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.DataAccessTypes;

internal sealed class DomainEventInterceptor(DomainEventDispatcher dispatcher) : SaveChangesInterceptor
{
    private const int MaxRounds = 10;

    private bool _isDispatching;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        EnsureNotDispatching();

        if (eventData.Context is not null && HasPendingEvents(eventData.Context))
            throw new InvalidOperationException(
                "Domain events are pending and their handlers are async; use SaveChangesAsync instead of SaveChanges");

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        EnsureNotDispatching();

        if (eventData.Context is not null)
            await DispatchEventsAsync(eventData.Context, cancellationToken);

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void EnsureNotDispatching()
    {
        if (_isDispatching)
        {
            throw new InvalidOperationException(
                "A domain event handler must not call SaveChanges; the save that dispatched the event writes its changes");
        }
    }

    private async Task DispatchEventsAsync(DbContext context, CancellationToken cancellationToken)
    {
        _isDispatching = true;

        try
        {
            for (var round = 0; round < MaxRounds; round++)
            {
                var domainEvents = TakePendingEvents(context);

                if (domainEvents.Count == 0)
                    return;

                foreach (var domainEvent in domainEvents)
                    await dispatcher.Dispatch(domainEvent, cancellationToken);
            }

            if (HasPendingEvents(context))
            {
                throw new InvalidOperationException(
                    $"Domain event handlers still raise new domain events after {MaxRounds} rounds; check them for a cycle");
            }
        }
        catch
        {
            // the events are already cleared, so a second save would write the change without its handlers
            context.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            _isDispatching = false;
        }
    }

    private static List<IDomainEvent> TakePendingEvents(DbContext context)
    {
        var domainEvents = new List<IDomainEvent>();

        foreach (var entry in context.ChangeTracker.Entries<AggregateRoot>())
        {
            domainEvents.AddRange(entry.Entity.Events.OfType<IDomainEvent>());
            entry.Entity.ClearEvents<IDomainEvent>();
        }

        return domainEvents;
    }

    private static bool HasPendingEvents(DbContext context) =>
        context.ChangeTracker
            .Entries<AggregateRoot>()
            .Any(e => e.Entity.Events.OfType<IDomainEvent>().Any());
}
