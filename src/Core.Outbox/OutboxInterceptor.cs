using System.Diagnostics;
using Core.DomainTypes;
using Core.Json;
using Core.Outbox.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.Outbox;

internal class OutboxInterceptor(IJsonSerializer jsonSerializer) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        StageOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        StageOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    // only integration events are staged, and cleared as staged so a retried or second save writes the rows already staged
    private void StageOutboxMessages(DbContext? context)
    {
        if (context is not IOutbox outboxContext)
            return;

        var correlationId = Activity.Current?.TraceId.ToString();

        var aggregates = context.ChangeTracker
            .Entries<AggregateRoot>()
            .Select(x => x.Entity)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            // serialize every event before tracking any, so a failure part-way stages nothing for this aggregate
            var messages = aggregate.Events
                .OfType<IIntegrationEvent>()
                .Select(integrationEvent => new OutboxMessage
                {
                    AggregateId = aggregate.Id,
                    OccurredOnUtc = integrationEvent.OccurredOnUtc,
                    Type = integrationEvent.GetType().FullName!,
                    Topic = RequireTopic(integrationEvent),
                    Content = jsonSerializer.Serialize(integrationEvent),
                    CorrelationId = correlationId,
                    IsBlocking = integrationEvent.IsBlocking
                })
                .ToList();

            outboxContext.OutboxMessages.AddRange(messages);
            aggregate.ClearEvents<IIntegrationEvent>();
        }
    }

    private static string RequireTopic(IIntegrationEvent integrationEvent) =>
        string.IsNullOrWhiteSpace(integrationEvent.Topic)
            ? throw new InvalidOperationException($"{integrationEvent.GetType().FullName} has no {nameof(IIntegrationEvent.Topic)}")
            : integrationEvent.Topic;
}
