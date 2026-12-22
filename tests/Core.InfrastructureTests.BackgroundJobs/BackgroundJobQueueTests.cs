using System.Diagnostics;
using Core.BackgroundJobs;
using Core.BackgroundJobs.Attributes;
using Core.BackgroundJobs.Errors;
using Core.CQRS;
using Core.CQRS.Decorators;
using Core.DataAccessTypes;
using Core.IntegrationTests.Shared;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.IntegrationTests.Shared.Infrastructure.TestEntities;
using Core.Logger;
using Core.ResultPattern;
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Core.InfrastructureTests.BackgroundJobs;

[Collection("BackgroundJobs")]
public class BackgroundJobQueueTests(PostgresFixture postgresFixture) : IntegrationTestBase(postgresFixture)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Retry(0)]
    public record TestCommand(Guid Id) : ICommand<Result>;

    public record CreateTestEntityCommand(Guid Id) : ICommand<Result>;

    public class CreateTestEntityHandler(TestDbContext db) : ICommandHandler<CreateTestEntityCommand, Result>
    {
        public Task<Result> Handle(CreateTestEntityCommand command, CancellationToken cancellationToken)
        {
            // no SaveChanges: the unit of work decorator commits
            db.TestEntities.Add(new TestEntity { Id = command.Id, Name = "from job" });

            return Task.FromResult(Result.Success);
        }
    }

    private readonly ICommandHandler<TestCommand, Result> _handler = Substitute.For<ICommandHandler<TestCommand, Result>>();

    private IHost _host = null!;
    private IServiceScope _scope = null!;

    private IBackgroundJobQueue Queue => _scope.ServiceProvider.GetRequiredService<IBackgroundJobQueue>();
    private JobStorage Storage => _host.Services.GetRequiredService<JobStorage>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Hangfire"] = PostgresFixture.ConnectionString
        });

        builder.Services.AddAppLogger();
        builder.Services.AddScoped(_ => PostgresFixture.CreateDbContext());
        builder.Services.AddUnitOfWork<TestDbContext>();
        builder.Services.AddBackgroundJobs(builder.Configuration, "Hangfire");
        builder.Services.AddOpenTelemetry().WithTracing();
        builder.Services.AddCqrs(typeof(BackgroundJobQueueTests).Assembly);
        // scoped, so the decorators wrapping it get the job's scope
        builder.Services.AddScoped(_ => _handler);
        builder.Services.AddCqrsDecorators();

        _host = builder.Build();
        await _host.StartAsync();

        _scope = _host.Services.CreateScope();
    }

    public override async Task DisposeAsync()
    {
        _scope?.Dispose();

        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        await base.DisposeAsync();
    }

    // jobs run on Hangfire's workers, so the test polls until the job reaches the state
    private async Task<StateData> WaitForState(string jobId, string state)
    {
        using var connection = Storage.GetConnection();
        using var timeout = new CancellationTokenSource(Timeout);

        while (true)
        {
            var current = connection.GetStateData(jobId);

            if (current?.Name == state)
                return current;

            await Task.Delay(50, timeout.Token);
        }
    }

    [Fact]
    public async Task Enqueue_Command_ShouldRunThroughDispatcherWithProductionRegistrations()
    {
        // Arrange
        var command = new CreateTestEntityCommand(Guid.NewGuid());

        // Act
        var jobId = Queue.Enqueue(command);
        await WaitForState(jobId, SucceededState.StateName);

        // Assert - the handler does not save, so the row exists only if the unit of work committed
        var entity = await Db.TestEntities.SingleOrDefaultAsync(e => e.Id == command.Id);

        entity.Should().NotBeNull();
    }

    [Fact]
    public async Task Schedule_Command_ShouldNotRunBeforeDelay()
    {
        // Arrange
        var scheduled = new TestCommand(Guid.NewGuid());
        var enqueued = new TestCommand(Guid.NewGuid());
        _handler.Handle(enqueued, Arg.Any<CancellationToken>()).Returns(Result.Success);
        using var connection = Storage.GetConnection();

        // Act
        var scheduledJobId = Queue.Schedule(scheduled, TimeSpan.FromHours(1));
        var enqueuedJobId = Queue.Enqueue(enqueued);
        await WaitForState(enqueuedJobId, SucceededState.StateName);

        // Assert - the enqueued command already ran, the scheduled one waits for its delay
        var state = connection.GetStateData(scheduledJobId);
        var enqueueAt = JobHelper.DeserializeDateTime(state.Data["EnqueueAt"]);

        state.Name.Should().Be(ScheduledState.StateName);
        enqueueAt.Should().BeCloseTo(DateTime.UtcNow.AddHours(1), TimeSpan.FromMinutes(1));
        await _handler.DidNotReceive().Handle(scheduled, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enqueue_FailingCommand_ShouldEndFailed()
    {
        // Arrange
        var command = new TestCommand(Guid.NewGuid());
        _handler.Handle(command, Arg.Any<CancellationToken>()).Returns(Result.Conflict("test failure"));

        // Act
        var jobId = Queue.Enqueue(command);
        var failed = await WaitForState(jobId, FailedState.StateName);

        // Assert
        failed.Data["ExceptionType"].Should().Be(typeof(CommandJobFailedException).FullName);
        failed.Data["ExceptionMessage"].Should().Contain("test failure");
    }

    [Fact]
    public async Task Enqueue_WithinActivity_ShouldRunWithParentTraceId()
    {
        // Arrange
        var command = new TestCommand(Guid.NewGuid());
        string? handlerTraceId = null;
        _handler.Handle(command, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            handlerTraceId = Activity.Current?.TraceId.ToString();
            return Result.Success;
        });
        // sampled like a traced request; the job's span follows its parent's sampling decision
        using var activity = new Activity("enqueuing-request") { ActivityTraceFlags = ActivityTraceFlags.Recorded }.Start();

        // Act
        var jobId = Queue.Enqueue(command);
        await WaitForState(jobId, SucceededState.StateName);

        // Assert
        handlerTraceId.Should().Be(activity.TraceId.ToString());
    }
}
