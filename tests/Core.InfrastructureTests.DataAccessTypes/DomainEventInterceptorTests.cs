using Core.CQRS;
using Core.CQRS.Decorators;
using Core.DataAccessTypes;
using Core.DateTimeProvider;
using Core.DomainEvents;
using Core.DomainTypes;
using Core.Encryption;
using Core.IntegrationTests.Shared;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.IntegrationTests.Shared.Infrastructure.TestEntities;
using Core.Json;
using Core.Logger;
using Core.Outbox;
using Core.RequestContext;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.InfrastructureTests.DataAccessTypes;

[Collection("DataAccessTypesTest")]
public class DomainEventInterceptorTests(PostgresFixture postgresFixture)
    : IntegrationTestBase(postgresFixture)
{
    private readonly HandledEvents _handled = new();

    private ServiceProvider _services = null!;
    private AsyncServiceScope _scope;

    protected override TestDbContext CreateDbContext()
    {
        _services = BuildServiceProvider();
        _scope = _services.CreateAsyncScope();

        return _scope.ServiceProvider.GetRequiredService<TestDbContext>();
    }

    private ServiceProvider BuildServiceProvider()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddAppLogger();
        services.AddSingleton<IJsonSerializer, TestJsonSerializer>();
        services.AddDbContext<TestDbContext>(o => o.UseNpgsql(PostgresFixture.ConnectionString));
        services.AddUnitOfWork<TestDbContext>();

        // outbox first on purpose: domain event handlers must still run before OutboxInterceptor
        services.AddOutbox<TestDbContext>(configuration);
        services.AddSharedDataAccessTypes();

        services.AddSingleton<IDateTimeProvider>(DateTimeProvider);
        services.AddSingleton<IUserProvider>(UserProvider);
        services.AddSingleton<IExpectedVersionProvider>(ExpectedVersionProvider);
        services.AddSingleton<IEncryptor>(Encryptor);
        services.AddSingleton(_handled);
        services.AddDomainEvents(typeof(DomainEventInterceptorTests).Assembly);
        services.AddCqrs(typeof(DomainEventInterceptorTests).Assembly);
        services.AddCqrsDecorators();

        return services.BuildServiceProvider();
    }

    public override async Task DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task Dispatch_WhenHandlerRaisesIntegrationEvent_ShouldCommitHandlerChangesAndOutboxMessage()
    {
        // Arrange
        var dispatcher = _scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        var related = new TestEntity { Name = "Related" };
        Db.TestEntities.Add(related);
        await Db.SaveChangesAsync();

        var entity = new TestEntity { Name = "Original" };
        // its handler renames related and raises an integration event on it
        entity.RaiseDomainEvent(new RenameRelatedAndPublishEvent(related.Id, DateTimeProvider.UtcNow));

        // Act
        var result = await dispatcher.Dispatch(new TestCommandA(entity));

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var savedEntity = await db.TestEntities.SingleOrDefaultAsync(x => x.Id == entity.Id);
        var savedRelated = await db.TestEntities.SingleAsync(x => x.Id == related.Id);
        var messages = await db.OutboxMessages.Where(x => x.AggregateId == related.Id).ToListAsync();

        result.IsSuccess.Should().BeTrue();
        savedEntity.Should().NotBeNull();
        savedRelated.Name.Should().Be("Renamed");
        messages.Should().ContainSingle().Which.Topic.Should().Be(RenameRelatedAndPublishEventHandler.RenamedTopic);
    }

    [Fact]
    public async Task Dispatch_WhenCommandFailsAfterSave_ShouldRollBackHandlerChangesAndOutboxMessages()
    {
        // Arrange
        var dispatcher = _scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        var related = new TestEntity { Name = "Related" };
        Db.TestEntities.Add(related);
        await Db.SaveChangesAsync();

        var entity = new TestEntity { Name = "Original" };
        // its handler renames related and raises an integration event on it
        entity.RaiseDomainEvent(new RenameRelatedAndPublishEvent(related.Id, DateTimeProvider.UtcNow));

        // Act - the command saves, so handlers run, and only then fails
        var result = await dispatcher.Dispatch(new TestCommandB(entity, Succeed: false));

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var savedEntity = await db.TestEntities.SingleOrDefaultAsync(x => x.Id == entity.Id);
        var savedRelated = await db.TestEntities.SingleAsync(x => x.Id == related.Id);
        var messages = await db.OutboxMessages.Where(x => x.AggregateId == related.Id).ToListAsync();

        result.IsSuccess.Should().BeFalse();
        // the handler did run, so there was something to roll back
        _handled.Events.Should().ContainSingle();
        savedEntity.Should().BeNull();
        savedRelated.Name.Should().Be("Related");
        messages.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenHandlerChangesEntities_ShouldStampThemInSameSave()
    {
        // Arrange
        UserProvider.UserId = Guid.NewGuid();

        var versionable = new VersionableEntity { Name = "Original" };
        Db.VersionableEntities.Add(versionable);
        await Db.SaveChangesAsync();

        var auditableId = Guid.NewGuid();
        var encryptableId = Guid.NewGuid();
        var entity = new TestEntity { Name = "Test" };
        // its handler adds the auditable and encryptable entities and changes the versionable one
        entity.RaiseDomainEvent(new ChangeStampedEntitiesEvent(
            auditableId, encryptableId, versionable.Id, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        // context without interceptors, so Secret is read as stored
        await using var db = PostgresFixture.CreateDbContext();
        var savedAuditable = await db.AuditableWithUserEntities.SingleOrDefaultAsync(x => x.Id == auditableId);
        var savedEncryptable = await db.EncryptableEntities.SingleOrDefaultAsync(x => x.Id == encryptableId);
        var savedVersionable = await db.VersionableEntities.SingleAsync(x => x.Id == versionable.Id);
        var history = await db.VersionableEntities
            .Where(x => x.VersionGroupId == versionable.Id && x.Id != versionable.Id)
            .ToListAsync();

        savedAuditable.Should().NotBeNull();
        savedAuditable.DateCreatedUtc.Should().Be(DateTimeProvider.UtcNow);
        savedAuditable.CreatedBy.Should().Be(UserProvider.UserId);
        savedEncryptable.Should().NotBeNull();
        savedEncryptable.Secret.Should().Be(Encryptor.Encrypt("secret"));
        savedVersionable.Name.Should().Be("Changed");
        savedVersionable.VersionId.Should().Be(1);
        history.Should().ContainSingle().Which.Name.Should().Be("Original");
    }

    [Fact]
    public async Task SaveChangesAsync_WithStaleExpectedVersionAndHandlerChangingVersionable_ShouldThrowAndSaveNothing()
    {
        // Arrange
        var edited = new VersionableEntity { Name = "Original" };
        var changedByHandler = new VersionableEntity { Name = "Original" };
        Db.VersionableEntities.AddRange(edited, changedByHandler);
        await Db.SaveChangesAsync();

        edited.Name = "Newer edit";
        await Db.SaveChangesAsync();

        // the client still edits version 0, the newest one is 1
        ExpectedVersionProvider.ExpectedVersion = 0;
        edited.Name = "Stale edit";

        var entity = new TestEntity { Name = "Test" };
        entity.RaiseDomainEvent(new ChangeStampedEntitiesEvent(
            Guid.NewGuid(), Guid.NewGuid(), changedByHandler.Id, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        var save = () => Db.SaveChangesAsync();

        // Assert
        await save.Should().ThrowAsync<DbUpdateConcurrencyException>();

        await using var db = PostgresFixture.CreateDbContext();
        var savedEdited = await db.VersionableEntities.SingleAsync(x => x.Id == edited.Id);
        var savedChangedByHandler = await db.VersionableEntities.SingleAsync(x => x.Id == changedByHandler.Id);

        savedEdited.Name.Should().Be("Newer edit");
        savedChangedByHandler.Name.Should().Be("Original");
    }

    [Fact]
    public async Task SaveChangesAsync_WhenOnlyHandlerChangesVersionable_ShouldIgnoreExpectedVersion()
    {
        // Arrange
        var changedByHandler = new VersionableEntity { Name = "Original" };
        Db.VersionableEntities.Add(changedByHandler);
        await Db.SaveChangesAsync();

        // sent by the client for another entity, doesn't match changedByHandler (version 0)
        ExpectedVersionProvider.ExpectedVersion = 5;

        var entity = new TestEntity { Name = "Test" };
        entity.RaiseDomainEvent(new ChangeStampedEntitiesEvent(
            Guid.NewGuid(), Guid.NewGuid(), changedByHandler.Id, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.VersionableEntities.SingleAsync(x => x.Id == changedByHandler.Id);

        saved.Name.Should().Be("Changed");
    }

    [Fact]
    public async Task SaveChangesAsync_WhenHandlersRaiseEventsUpToRoundLimit_ShouldDispatchAllInSameSave()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        // each event raises the next one: 1 + 9 = 10 rounds, exactly the limit
        entity.RaiseDomainEvent(new ChainedEvent(entity.Id, Remaining: 9, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);

        _handled.Events.Should().HaveCount(10);
        entity.Events.Should().BeEmpty();
        saved.Should().BeTrue();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenHandlersRaiseEventsOverRoundLimit_ShouldThrowAndSaveNothing()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        // 1 + 10 = 11 rounds, one over the limit
        entity.RaiseDomainEvent(new ChainedEvent(entity.Id, Remaining: 10, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        var save = () => Db.SaveChangesAsync();

        // Assert
        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("*10 rounds*");

        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);

        _handled.Events.Should().HaveCount(10);
        saved.Should().BeFalse();
    }

    [Fact]
    public async Task SaveChanges_WithPendingDomainEvent_ShouldThrowAndSaveNothing()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseDomainEvent(new ChainedEvent(entity.Id, Remaining: 0, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        var save = () => Db.SaveChanges();

        // Assert
        save.Should().Throw<InvalidOperationException>().WithMessage("*SaveChangesAsync*");

        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);

        saved.Should().BeFalse();
    }

    [Fact]
    public async Task SaveChanges_WithoutDomainEvents_ShouldSaveAndStageIntegrationEvents()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        Db.SaveChanges();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);
        var messages = await db.OutboxMessages.Where(x => x.AggregateId == entity.Id).ToListAsync();

        saved.Should().BeTrue();
        messages.Should().ContainSingle();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenRetriedAfterDatabaseError_ShouldNotRunHandlersAgain()
    {
        // Arrange
        var existing = new TestEntity { Name = "Existing" };
        await using (var seedContext = PostgresFixture.CreateDbContext())
        {
            seedContext.TestEntities.Add(existing);
            await seedContext.SaveChangesAsync();
        }

        var entity = new TestEntity { Name = "Test" };
        entity.RaiseDomainEvent(new ChainedEvent(entity.Id, Remaining: 0, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // duplicate id makes the first save fail in the database, after the handler ran
        var duplicate = new TestEntity { Id = existing.Id, Name = "Duplicate" };
        Db.TestEntities.Add(duplicate);

        // Act
        var failedSave = () => Db.SaveChangesAsync();
        await failedSave.Should().ThrowAsync<DbUpdateException>();

        Db.Entry(duplicate).State = EntityState.Detached;
        await Db.SaveChangesAsync();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);

        _handled.Events.Should().ContainSingle();
        saved.Should().BeTrue();
    }

    [Fact]
    public async Task SaveChangesAsync_AfterHandlerThrew_ShouldNotSaveLeftoverChanges()
    {
        // Arrange
        var addedByHandlerId = Guid.NewGuid();
        var entity = new TestEntity { Name = "Test" };
        // its handler adds an entity and then throws
        entity.RaiseDomainEvent(new FailingEvent(addedByHandlerId, DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);

        // Act
        var failedSave = () => Db.SaveChangesAsync();
        await failedSave.Should().ThrowAsync<InvalidOperationException>().WithMessage("handler failed");

        var written = await Db.SaveChangesAsync();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id || x.Id == addedByHandlerId);

        written.Should().Be(0);
        saved.Should().BeFalse();
    }

    [Fact]
    public async Task SaveChangesAsync_WhenHandlerSaves_ShouldThrowAndAllowLaterSave()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        // its handler calls SaveChangesAsync
        entity.RaiseDomainEvent(new SavingEvent(DateTimeProvider.UtcNow));
        Db.TestEntities.Add(entity);
        var later = new TestEntity { Name = "Later" };

        // Act
        var save = () => Db.SaveChangesAsync();
        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("*must not call SaveChanges*");

        Db.TestEntities.Add(later);
        await Db.SaveChangesAsync();

        // Assert
        await using var db = PostgresFixture.CreateDbContext();
        var saved = await db.TestEntities.AnyAsync(x => x.Id == entity.Id);
        var savedLater = await db.TestEntities.AnyAsync(x => x.Id == later.Id);

        saved.Should().BeFalse();
        savedLater.Should().BeTrue();
    }
}

public class HandledEvents
{
    public List<IDomainEvent> Events { get; } = [];
}

public record RenameRelatedAndPublishEvent(Guid RelatedId, DateTime OccurredOnUtc) : IDomainEvent;

public class RenameRelatedAndPublishEventHandler(TestDbContext db, HandledEvents handled) : IDomainEventHandler<RenameRelatedAndPublishEvent>
{
    public const string RenamedTopic = "test-entity.renamed";

    public async Task Handle(RenameRelatedAndPublishEvent domainEvent, CancellationToken cancellationToken)
    {
        handled.Events.Add(domainEvent);

        var related = await db.TestEntities.SingleAsync(x => x.Id == domainEvent.RelatedId, cancellationToken);
        related.Name = "Renamed";
        // integration event, ends up in the outbox
        related.RaiseEventWithTopic(domainEvent.OccurredOnUtc, RenamedTopic);
    }
}

public record ChangeStampedEntitiesEvent(
    Guid AuditableId,
    Guid EncryptableId,
    Guid VersionableId,
    DateTime OccurredOnUtc) : IDomainEvent;

public class ChangeStampedEntitiesEventHandler(TestDbContext db) : IDomainEventHandler<ChangeStampedEntitiesEvent>
{
    public async Task Handle(ChangeStampedEntitiesEvent domainEvent, CancellationToken cancellationToken)
    {
        db.AuditableWithUserEntities.Add(new AuditableWithUserEntity { Id = domainEvent.AuditableId, Name = "Added" });
        db.EncryptableEntities.Add(new EncryptableEntity { Id = domainEvent.EncryptableId, Secret = "secret" });

        var versionable = await db.VersionableEntities
            .SingleAsync(x => x.Id == domainEvent.VersionableId, cancellationToken);
        versionable.Name = "Changed";
    }
}

public record ChainedEvent(Guid AggregateId, int Remaining, DateTime OccurredOnUtc) : IDomainEvent;

public class ChainedEventHandler(TestDbContext db, HandledEvents handled) : IDomainEventHandler<ChainedEvent>
{
    public Task Handle(ChainedEvent domainEvent, CancellationToken cancellationToken)
    {
        handled.Events.Add(domainEvent);

        // raised while handling, so it needs another round
        if (domainEvent.Remaining > 0)
        {
            db.TestEntities.Local
                .Single(x => x.Id == domainEvent.AggregateId)
                .RaiseDomainEvent(domainEvent with { Remaining = domainEvent.Remaining - 1 });
        }

        return Task.CompletedTask;
    }
}

public record FailingEvent(Guid AddedEntityId, DateTime OccurredOnUtc) : IDomainEvent;

public class FailingEventHandler(TestDbContext db) : IDomainEventHandler<FailingEvent>
{
    public Task Handle(FailingEvent domainEvent, CancellationToken cancellationToken)
    {
        db.TestEntities.Add(new TestEntity { Id = domainEvent.AddedEntityId, Name = "Added by handler" });

        throw new InvalidOperationException("handler failed");
    }
}

public record SavingEvent(DateTime OccurredOnUtc) : IDomainEvent;

public class SavingEventHandler(TestDbContext db) : IDomainEventHandler<SavingEvent>
{
    public Task Handle(SavingEvent domainEvent, CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);
}
