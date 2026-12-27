using System.Net;
using Core.Bootstrap;
using Core.CQRS;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.IntegrationTests.Shared.Infrastructure.TestEntities;
using Core.KafkaProducer;
using Core.Outbox.Commands;
using Core.Outbox.Entities;
using Core.Permissions;
using Core.RequestContext;
using Core.ResultPattern;
using FluentAssertions;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Core.InfrastructureTests.Bootstrap;

[Collection("Bootstrap")]
public class AddCoreWithOutboxTests(PostgresFixture postgresFixture) : IAsyncLifetime
{
    private const string DeadLettersEndpoint = "/api/outbox/dead-letters";

    private readonly TestExpectedVersionProvider _expectedVersion = new();

    private WebApplicationBuilder _builder = null!;

    public async Task InitializeAsync()
    {
        // before any app starts: EnsureCreated skips a database that already has Hangfire's tables
        await postgresFixture.EnsureSchemaCreatedAsync();

        _builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(AddCoreWithOutboxTests).Assembly.GetName().Name
        });
        _builder.WebHost.UseTestServer();
        _builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Hangfire"] = postgresFixture.ConnectionString,
            ["Encryption:Key"] = Convert.ToBase64String(new byte[32]),
            ["Kafka:Producer:BootstrapServers"] = "localhost:1",
            // no scheduled run during the tests
            ["Outbox:ProcessCron"] = "0 0 1 1 *",
            ["S3:ServiceUrl"] = "http://localhost:3900",
            ["S3:Region"] = "garage",
            ["S3:AccessKey"] = "access-key",
            ["S3:SecretKey"] = "secret-key",
            ["S3:Bucket"] = "bucket",
            ["StoredFiles:MarkUploadedCron"] = "0 0 1 1 *",
            ["StoredFiles:CleanupCron"] = "0 0 1 1 *"
        });
        _builder.Services.AddControllers();
        _builder.Services.AddAuthentication(TestAuthHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AddOutbox_WithNothingElse_ShouldStartWithPartsItNeeds()
    {
        // Arrange
        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core => core.AddOutbox<TestDbContext>());
        await using var app = _builder.Build();

        // Act
        await app.StartAsync();

        // Assert
        await using var scope = app.Services.CreateAsyncScope();
        var producer = scope.ServiceProvider.GetService<IProducer<OutboxMessage>>();
        var permissionChecker = scope.ServiceProvider.GetService<IPermissionChecker>();
        var hangfireServers = app.Services.GetServices<IHostedService>().OfType<BackgroundJobServerHostedService>();

        producer.Should().NotBeNull();
        permissionChecker.Should().NotBeNull();
        hangfireServers.Should().ContainSingle();
    }

    [Fact]
    public async Task AddOutbox_WithStorage_ShouldAddSharedPartsOnce()
    {
        // Arrange
        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core => core
            .AddOutbox<TestDbContext>()
            .AddStorage<TestDbContext>());

        // Act
        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();

        // Assert
        var hangfireServers = app.Services.GetServices<IHostedService>().OfType<BackgroundJobServerHostedService>();
        var interceptors = scope.ServiceProvider.GetServices<IInterceptor>().Select(i => i.GetType());

        hangfireServers.Should().ContainSingle();
        interceptors.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dispatch_WhenEventHandlerRaisesIntegrationEvent_ShouldCommitItToOutbox(bool outboxFirst)
    {
        // Arrange
        var versionable = new VersionableEntity { Name = "Original" };
        var related = new VersionableEntity { Name = "Original" };
        var aggregate = new TestEntity { Name = "Aggregate" };
        await using var db = postgresFixture.CreateDbContext();
        db.AddRange(versionable, related, aggregate);
        await db.SaveChangesAsync();

        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core =>
        {
            if (outboxFirst)
                core.AddOutbox<TestDbContext>().AddDataAccess<TestDbContext>();
            else
                core.AddDataAccess<TestDbContext>().AddOutbox<TestDbContext>();
        });
        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act
        var result = await dispatcher.Dispatch(new RenameEntityCommand(versionable.Id, aggregate.Id, related.Id));

        // Assert
        var messages = await db.OutboxMessages.Where(x => x.AggregateId == aggregate.Id).ToListAsync();
        // version increased, so VersionableInterceptor ran after the handler and saw its change
        var savedRelated = await db.VersionableEntities.AsNoTracking().SingleAsync(x => x.Id == related.Id);

        result.IsSuccess.Should().BeTrue();
        messages.Should().ContainSingle();
        savedRelated.Name.Should().Be("Renamed by handler");
        savedRelated.VersionId.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dispatch_WithStaleExpectedVersion_ShouldConflictBeforeEventHandlersRun(bool outboxFirst)
    {
        // Arrange
        var versionable = new VersionableEntity { Name = "Original", VersionId = 1 };
        var related = new VersionableEntity { Name = "Original" };
        var aggregate = new TestEntity { Name = "Aggregate" };
        await using var db = postgresFixture.CreateDbContext();
        db.AddRange(versionable, related, aggregate);
        await db.SaveChangesAsync();
        _expectedVersion.ExpectedVersion = 0;

        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core =>
        {
            if (outboxFirst)
                core.AddOutbox<TestDbContext>().AddDataAccess<TestDbContext>();
            else
                core.AddDataAccess<TestDbContext>().AddOutbox<TestDbContext>();
        });
        _builder.Services.AddSingleton<IExpectedVersionProvider>(_expectedVersion);
        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act - after the handlers two versionable entities would be modified, and the check skips that
        var result = await dispatcher.Dispatch(new RenameEntityCommand(versionable.Id, aggregate.Id, related.Id));

        // Assert
        var saved = await db.VersionableEntities.AsNoTracking().SingleAsync(x => x.Id == versionable.Id);

        result.Code.Should().Be(ResultCode.Conflict);
        saved.Name.Should().Be("Original");
    }

    [Fact]
    public async Task Dispatch_WithOutboxCommand_ShouldCommit()
    {
        // Arrange
        var deadLetter = new DeadLetterOutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = "type",
            Topic = "topic",
            Content = "{}"
        };
        await using var db = postgresFixture.CreateDbContext();
        db.DeadLetterOutboxMessages.Add(deadLetter);
        await db.SaveChangesAsync();

        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core => core.AddOutbox<TestDbContext>());
        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act - the lib's handler doesn't save, so only a decorated one stores the change
        await dispatcher.Dispatch(new DiscardDeadLetterCommand(deadLetter.Id));

        // Assert
        var stillDead = await db.DeadLetterOutboxMessages.AnyAsync(x => x.Id == deadLetter.Id);

        stillDead.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, HttpStatusCode.Unauthorized)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task GetDeadLetters_WithAndWithoutOutboxPart_ShouldBeReachableOnlyWithIt(bool withOutbox, HttpStatusCode expected)
    {
        // Arrange
        _builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql(postgresFixture.ConnectionString));
        _builder.AddCore(typeof(AddCoreWithOutboxTests).Assembly, core =>
        {
            if (withOutbox)
                core.AddOutbox<TestDbContext>();
            else
                core.AddPermissions<TestDbContext>();
        });
        await using var app = _builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        // Act
        var response = await app.GetTestClient().GetAsync(DeadLettersEndpoint);

        // Assert
        response.StatusCode.Should().Be(expected);
    }
}
