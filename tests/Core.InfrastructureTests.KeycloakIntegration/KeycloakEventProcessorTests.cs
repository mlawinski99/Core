using Core.Identity.Domain;
using Core.IntegrationTests.Shared;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.KeycloakSync;
using Core.Tests.Shared;
using Microsoft.Extensions.Logging;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Core.InfrastructureTests.KeycloakIntegration;

[Collection("Keycloak")]
public class KeycloakEventProcessorTests(PostgresFixture postgresFixture, KeycloakFixture keycloakFixture)
    : IntegrationTestBase(postgresFixture)
{
    [Fact]
    public async Task KeycloakEventProcessor_WithCreateUserEvent_ShouldSyncUserFromKeycloak()
    {
        // Arrange
        await Db.Users.IgnoreQueryFilters().ExecuteDeleteAsync();
        await Db.KeycloakAdminEvents.ExecuteDeleteAsync();

        var keycloakEvent = new KeycloakAdminEvent
        {
            OperationType = "CREATE",
            ResourceType = "USER",
            ResourcePath = $"users/{KeycloakTestUsersData.TestUserId}",
            Time = DateTimeProvider.UtcNow,
            IsProcessed = false
        };

        Db.KeycloakAdminEvents.Add(keycloakEvent);
        await Db.SaveChangesAsync();

        var keycloakService = keycloakFixture.CreateKeycloakService();
        var logger = new TestLogger<KeycloakEventProcessor<TestDbContext>>();
        var processor = new KeycloakEventProcessor<TestDbContext>(Db, keycloakService,
            DateTimeProvider, logger);

        // Act
        await processor.Run();

        // Assert
        var user = await Db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserId));
        user.Should().NotBeNull();
        user.UserName.Should().Be(KeycloakTestUsersData.TestUsername);
        user.Email.Should().Be(KeycloakTestUsersData.TestEmail);

        var processedEvent = await Db.KeycloakAdminEvents.AsNoTracking().FirstAsync(e => e.Id == keycloakEvent.Id);
        processedEvent.IsProcessed.Should().BeTrue();
    }

    [Fact]
    public async Task KeycloakEventProcessor_WithUpdateUserEvent_ShouldUpdateExistingUser()
    {
        // Arrange
        await Db.Users.IgnoreQueryFilters().ExecuteDeleteAsync();
        await Db.KeycloakAdminEvents.ExecuteDeleteAsync();

        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            KeycloakId = Guid.Parse(KeycloakTestUsersData.TestUserId),
            UserName = "oldusername",
            Email = "old@test.com"
        };
        Db.Users.Add(existingUser);

        var keycloakEvent = new KeycloakAdminEvent
        {
            OperationType = "UPDATE",
            ResourceType = "USER",
            ResourcePath = $"users/{KeycloakTestUsersData.TestUserId}",
            Time = DateTimeProvider.UtcNow,
            IsProcessed = false
        };
        Db.KeycloakAdminEvents.Add(keycloakEvent);
        await Db.SaveChangesAsync();

        var keycloakService = keycloakFixture.CreateKeycloakService();
        var logger = new TestLogger<KeycloakEventProcessor<TestDbContext>>();
        var processor = new KeycloakEventProcessor<TestDbContext>(Db, keycloakService,
            DateTimeProvider, logger);

        // Act
        await processor.Run();

        // Assert - AsNoTracking so a missing persist is visible
        var user = await Db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserId));
        user.Should().NotBeNull();
        user.UserName.Should().Be(KeycloakTestUsersData.TestUsername);
        user.Email.Should().Be(KeycloakTestUsersData.TestEmail);
    }

    [Fact]
    public async Task KeycloakEventProcessor_WithDeleteUserEvent_ShouldSoftDeleteAndAnonymizeUser()
    {
        // Arrange
        await Db.Users.IgnoreQueryFilters().ExecuteDeleteAsync();
        await Db.KeycloakAdminEvents.ExecuteDeleteAsync();

        var anonymizedValue = "User Deleted";

        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            KeycloakId = Guid.Parse(KeycloakTestUsersData.TestUserId),
            UserName = KeycloakTestUsersData.TestUsername,
            Email = KeycloakTestUsersData.TestEmail
        };
        Db.Users.Add(existingUser);

        var keycloakEvent = new KeycloakAdminEvent
        {
            OperationType = "DELETE",
            ResourceType = "USER",
            ResourcePath = $"users/{KeycloakTestUsersData.TestUserId}",
            Time = DateTimeProvider.UtcNow,
            IsProcessed = false
        };
        Db.KeycloakAdminEvents.Add(keycloakEvent);
        await Db.SaveChangesAsync();

        var keycloakService = keycloakFixture.CreateKeycloakService();
        var logger = new TestLogger<KeycloakEventProcessor<TestDbContext>>();
        await using var encryptedDb = PostgresFixture.CreateEncryptedDbContext(Encryptor);
        var processor = new KeycloakEventProcessor<TestDbContext>(encryptedDb, keycloakService,
            DateTimeProvider, logger);

        // Act
        await processor.Run();

        // Assert
        var user = await Db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserId));
        user.Should().BeNull();

        var deletedUser = await Db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserId));
        deletedUser.Should().NotBeNull();
        deletedUser.IsDeleted.Should().BeTrue();
        deletedUser.DateDeletedUtc.Should().Be(DateTimeProvider.UtcNow);
        deletedUser.DateModifiedUtc.Should().Be(DateTimeProvider.UtcNow);
        deletedUser.UserName.Should().Be(Encryptor.Encrypt(anonymizedValue));
        deletedUser.Email.Should().Be(Encryptor.Encrypt(anonymizedValue));

        var processedEvent = await Db.KeycloakAdminEvents.AsNoTracking().FirstAsync(e => e.Id == keycloakEvent.Id);
        processedEvent.IsProcessed.Should().BeTrue();
    }

    [Fact]
    public async Task KeycloakEventProcessor_WhenOneEventFailsToSave_ShouldStillProcessRemainingEvents()
    {
        // Arrange
        await Db.Users.IgnoreQueryFilters().ExecuteDeleteAsync();
        await Db.KeycloakAdminEvents.ExecuteDeleteAsync();

        // testUserNoEmail has no email in Keycloak - throw error
        var failingEvent = new KeycloakAdminEvent
        {
            OperationType = "CREATE",
            ResourceType = "USER",
            ResourcePath = $"users/{KeycloakTestUsersData.TestUserNoEmailId}",
            Time = DateTimeProvider.UtcNow,
            IsProcessed = false
        };
        var validEvent = new KeycloakAdminEvent
        {
            OperationType = "CREATE",
            ResourceType = "USER",
            ResourcePath = $"users/{KeycloakTestUsersData.TestUserId}",
            Time = DateTimeProvider.UtcNow.AddSeconds(1),
            IsProcessed = false
        };
        Db.KeycloakAdminEvents.AddRange(failingEvent, validEvent);
        await Db.SaveChangesAsync();

        var logger = new TestLogger<KeycloakEventProcessor<TestDbContext>>();
        var processor = new KeycloakEventProcessor<TestDbContext>(Db, keycloakFixture.CreateKeycloakService(),
            DateTimeProvider, logger);

        // Act
        await processor.Run();

        // Assert
        var validUser = await Db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserId));
        validUser.Should().NotBeNull();
        validUser.UserName.Should().Be(KeycloakTestUsersData.TestUsername);

        var processedValidEvent = await Db.KeycloakAdminEvents
            .AsNoTracking()
            .FirstAsync(e => e.Id == validEvent.Id);
        processedValidEvent.IsProcessed.Should().BeTrue();

        var failedUser = await Db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.KeycloakId == Guid.Parse(KeycloakTestUsersData.TestUserNoEmailId));
        failedUser.Should().BeNull();

        var unprocessedFailedEvent = await Db.KeycloakAdminEvents
            .AsNoTracking()
            .FirstAsync(e => e.Id == failingEvent.Id);
        unprocessedFailedEvent.IsProcessed.Should().BeFalse();

        logger.Entries.Should().ContainSingle(e =>
            e.Level == LogLevel.Error && e.Exception != null && e.Args.Contains(failingEvent.Id));
    }

    [Fact]
    public async Task KeycloakEventProcessor_WithNoEvents_ShouldSyncNothing()
    {
        // Arrange
        await Db.Users.IgnoreQueryFilters().ExecuteDeleteAsync();
        await Db.KeycloakAdminEvents.ExecuteDeleteAsync();

        var keycloakService = keycloakFixture.CreateKeycloakService();
        var logger = new TestLogger<KeycloakEventProcessor<TestDbContext>>();
        var processor = new KeycloakEventProcessor<TestDbContext>(Db, keycloakService,
            DateTimeProvider, logger);

        // Act
        await processor.Run();

        // Assert
        var users = await Db.Users.IgnoreQueryFilters().ToListAsync();
        users.Should().BeEmpty();
    }
}
