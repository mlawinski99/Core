using Core.Json;
using Core.IntegrationTests.Shared;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.IntegrationTests.Shared.Infrastructure.TestEntities;
using Core.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Core.InfrastructureTests.Outbox;

[Collection("Outbox")]
public class OutboxInterceptorTests(PostgresFixture postgresFixture)
    : IntegrationTestBase(postgresFixture)
{
    protected override TestDbContext CreateDbContext() =>
        PostgresFixture.CreateDbContext(new OutboxInterceptor(new TestJsonSerializer()));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavingChanges_WithAggregateDomainEvents_ShouldWriteOutboxMessagesAndClearEvents(bool useAsync)
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        if (useAsync) await Db.SaveChangesAsync();
        else Db.SaveChanges();

        // Assert
        var message = await Db.OutboxMessages
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Content.Contains(entity.Id.ToString()));
        message.Should().NotBeNull();
        message.Type.Should().Be(typeof(TestEntityCreatedEvent).FullName);
        message.Outcome.Should().BeNull();
        entity.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task SavingChanges_WithDomainEvent_ShouldNotWriteOutboxMessageAndKeepEventOnAggregate()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseRenamedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var written = await Db.OutboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.AggregateId == entity.Id);
        written.Should().BeFalse();
        entity.Events.Should().ContainSingle().Which.Should().BeOfType<TestEntityRenamedEvent>();
    }

    [Fact]
    public async Task SavingChanges_WithDomainAndIntegrationEvents_ShouldStageOnlyIntegrationEventWithTopic()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseRenamedEvent(DateTimeProvider.UtcNow);
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var messages = await Db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.AggregateId == entity.Id)
            .ToListAsync();
        messages.Should().ContainSingle();
        messages[0].Topic.Should().Be(TestEntityCreatedEvent.TopicName);
        messages[0].Type.Should().Be(typeof(TestEntityCreatedEvent).FullName);
        messages[0].IsBlocking.Should().BeFalse();
        entity.Events.Should().ContainSingle().Which.Should().BeOfType<TestEntityRenamedEvent>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SavingChanges_WithBlankTopic_ShouldFailSave(string topic)
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseEventWithTopic(DateTimeProvider.UtcNow, topic);
        Db.TestEntities.Add(entity);

        // Act
        var save = () => Db.SaveChangesAsync();

        // Assert
        await save.Should().ThrowAsync<InvalidOperationException>();

        var saved = await Db.TestEntities
            .AsNoTracking()
            .AnyAsync(x => x.Id == entity.Id);
        saved.Should().BeFalse();
    }

    [Fact]
    public async Task SavingChanges_WithBlockingEvent_ShouldCopyIsBlockingToOutboxMessage()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseBlockingEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var message = await Db.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.AggregateId == entity.Id);
        message.IsBlocking.Should().BeTrue();
    }

    [Fact]
    public async Task SavingChanges_WithAggregateDomainEvents_ShouldCopyOccurredOnUtcToOutboxMessage()
    {
        // Arrange
        var occurredOnUtc = DateTimeProvider.UtcNow.AddMinutes(-5);
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseCreatedEvent(occurredOnUtc);
        Db.TestEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var message = await Db.OutboxMessages
            .AsNoTracking()
            .SingleAsync(x => x.AggregateId == entity.Id);
        message.OccurredOnUtc.Should().Be(occurredOnUtc);
    }

    [Fact]
    public async Task SavingChanges_WhenSaveFailsAndIsRetried_ShouldAddOutboxMessagesOnlyOnce()
    {
        // Arrange
        var existing = new TestEntity { Name = "Existing" };
        await using (var seedContext = PostgresFixture.CreateDbContext())
        {
            seedContext.TestEntities.Add(existing);
            await seedContext.SaveChangesAsync();
        }

        var entity = new TestEntity { Id = existing.Id, Name = "Test" };
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        var failedSave = () => Db.SaveChangesAsync();
        await failedSave.Should().ThrowAsync<DbUpdateException>();

        entity.Events.Should().BeEmpty();

        entity.Id = Guid.NewGuid();
        await Db.SaveChangesAsync();

        // Assert
        var messages = await Db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.Content.Contains(existing.Id.ToString()))
            .ToListAsync();

        messages.Should().ContainSingle();
    }

    [Fact]
    public async Task SavingChanges_WithSecondSaveInSameTransaction_ShouldStageEachEventOnce()
    {
        // Arrange
        var entity = new TestEntity { Name = "Test" };
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        Db.TestEntities.Add(entity);

        // Act
        await using var transaction = await Db.Database.BeginTransactionAsync();
        await Db.SaveChangesAsync();

        entity.Name = "Changed";
        await Db.SaveChangesAsync();

        await transaction.CommitAsync();

        // Assert
        var messages = await Db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.Content.Contains(entity.Id.ToString()))
            .ToListAsync();

        messages.Should().ContainSingle();
    }

    [Fact]
    public async Task SavingChanges_WhenSerializationFailsPartway_ShouldNotDuplicateEarlierEventsOnRetry()
    {
        // Arrange
        var serializer = new FailingJsonSerializer { FailOnCall = 2 };
        await using var db = PostgresFixture.CreateDbContext(new OutboxInterceptor(serializer));

        var entity = new TestEntity { Name = "Test" };
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        entity.RaiseCreatedEvent(DateTimeProvider.UtcNow);
        db.TestEntities.Add(entity);

        // Act
        var failedSave = () => db.SaveChangesAsync();
        await failedSave.Should().ThrowAsync<InvalidOperationException>();

        serializer.FailOnCall = 0;
        await db.SaveChangesAsync();

        // Assert
        var messages = await db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.AggregateId == entity.Id)
            .ToListAsync();

        messages.Should().HaveCount(2);
    }

    private class FailingJsonSerializer : IJsonSerializer
    {
        private readonly TestJsonSerializer _inner = new();
        private int _calls;

        public int FailOnCall { get; set; }

        public T Deserialize<T>(string value) => _inner.Deserialize<T>(value);

        public string Serialize<T>(T value)
        {
            _calls++;

            if (_calls == FailOnCall)
                throw new InvalidOperationException();

            return _inner.Serialize(value);
        }
    }
}
