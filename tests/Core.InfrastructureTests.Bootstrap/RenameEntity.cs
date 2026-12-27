using Core.CQRS;
using Core.DomainEvents;
using Core.DomainTypes;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.ResultPattern;
using Microsoft.EntityFrameworkCore;

namespace Core.InfrastructureTests.Bootstrap;

public record RenameEntityCommand(Guid VersionableId, Guid AggregateId, Guid RelatedVersionableId) : ICommand<Result>;

// saves nothing itself, so its changes are stored only when the handler is decorated
internal sealed class RenameEntityHandler(TestDbContext db) : ICommandHandler<RenameEntityCommand, Result>
{
    public async Task<Result> Handle(RenameEntityCommand command, CancellationToken cancellationToken)
    {
        var versionable = await db.VersionableEntities.SingleAsync(x => x.Id == command.VersionableId, cancellationToken);
        versionable.Name = "Renamed";

        var aggregate = await db.TestEntities.SingleAsync(x => x.Id == command.AggregateId, cancellationToken);
        aggregate.RaiseDomainEvent(new EntityRenamedEvent(aggregate.Id, command.RelatedVersionableId, DateTime.UtcNow));

        return Result.Success;
    }
}

public record EntityRenamedEvent(Guid AggregateId, Guid RelatedVersionableId, DateTime OccurredOnUtc) : IDomainEvent;

// changes a second versionable entity and raises an integration event
internal sealed class EntityRenamedEventHandler(TestDbContext db) : IDomainEventHandler<EntityRenamedEvent>
{
    public async Task Handle(EntityRenamedEvent domainEvent, CancellationToken cancellationToken)
    {
        var related = await db.VersionableEntities.SingleAsync(x => x.Id == domainEvent.RelatedVersionableId, cancellationToken);
        related.Name = "Renamed by handler";

        var aggregate = await db.TestEntities.SingleAsync(x => x.Id == domainEvent.AggregateId, cancellationToken);
        aggregate.RaiseCreatedEvent(domainEvent.OccurredOnUtc);
    }
}
