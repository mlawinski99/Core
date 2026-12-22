using Core.BackgroundJobs;
using Core.BackgroundJobs.Attributes;
using Core.BackgroundJobs.Jobs;
using Core.CQRS;
using Core.ResultPattern;
using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.Storage;
using NSubstitute;
using Xunit;

namespace Core.UnitTests.BackgroundJobs;

public class CommandJobFilterProviderTests
{
    private readonly BackgroundJobFilterProvider _provider = new(defaultRetryAttempts: 3);

    private record TestCommand : ICommand<Result>;

    [Retry(5)]
    private record TestRetryCommand : ICommand<Result>;

    [DisallowConcurrentExecution(900)]
    private record TestNonConcurrentCommand : ICommand<Result>;

    [DisallowConcurrentExecution(900, nameof(TestKeyedCommand.OrderId))]
    private record TestKeyedCommand(string OrderId) : ICommand<Result>;

    [DisallowConcurrentExecution(900, "Missing")]
    private record TestMissingKeyCommand(string OrderId) : ICommand<Result>;

    private class TestJob : IBackgroundJob
    {
        public Task Run(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public void GetFilters_CommandJobWithRetryAttribute_ShouldUseAttemptsFromCommand()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestRetryCommand(), CancellationToken.None));

        // Act
        var retry = _provider.GetFilters(job).Select(f => f.Instance).OfType<AutomaticRetryAttribute>().Single();

        // Assert
        retry.Attempts.Should().Be(5);
    }

    [Fact]
    public void GetFilters_CommandJobWithoutDisallowConcurrentExecution_ShouldNotAddDisableConcurrentExecutionFilter()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestCommand(), CancellationToken.None));

        // Act
        var filters = _provider.GetFilters(job).Select(f => f.Instance).ToList();

        // Assert
        filters.Should().NotContain(f => f is DisableConcurrentExecutionAttribute);
    }

    [Fact]
    public void GetFilters_CommandJobWithDisallowConcurrentExecution_ShouldLockOnCommandType()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestNonConcurrentCommand(), CancellationToken.None));
        var connection = Substitute.For<IStorageConnection>();
        var context = new PerformingContext(new PerformContext(
            Substitute.For<JobStorage>(),
            connection,
            new BackgroundJob("1", job, DateTime.UtcNow),
            Substitute.For<IJobCancellationToken>()));
        var concurrency = _provider.GetFilters(job)
            .Select(f => f.Instance)
            .OfType<DisableConcurrentExecutionAttribute>()
            .Single();

        // Act
        concurrency.OnPerforming(context);

        // Assert
        connection.Received(1).AcquireDistributedLock(
            Arg.Is<string>(r => r.Contains(typeof(TestNonConcurrentCommand).FullName!, StringComparison.OrdinalIgnoreCase)),
            TimeSpan.FromSeconds(900));
    }

    [Fact]
    public void GetFilters_KeyedCommandJob_ShouldLockOnCommandTypeAndKey()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestKeyedCommand("order-1"), CancellationToken.None));
        var connection = Substitute.For<IStorageConnection>();
        var context = new PerformingContext(new PerformContext(
            Substitute.For<JobStorage>(),
            connection,
            new BackgroundJob("1", job, DateTime.UtcNow),
            Substitute.For<IJobCancellationToken>()));
        var concurrency = _provider.GetFilters(job)
            .Select(f => f.Instance)
            .OfType<DisableConcurrentExecutionAttribute>()
            .Single();

        // Act
        concurrency.OnPerforming(context);

        // Assert
        connection.Received(1).AcquireDistributedLock(
            Arg.Is<string>(r => r.EndsWith($"{typeof(TestKeyedCommand).FullName}:order-1", StringComparison.OrdinalIgnoreCase)),
            TimeSpan.FromSeconds(900));
    }

    [Fact]
    public void GetFilters_CommandJobWithUnknownConcurrencyKey_ShouldThrow()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestMissingKeyCommand("order-1"), CancellationToken.None));

        // Act
        var act = () => _provider.GetFilters(job).ToList();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*TestMissingKeyCommand*Missing*");
    }

    [Fact]
    public void GetFilters_CommandJob_ShouldFailWhenAttemptsRunOut()
    {
        // Arrange
        var job = Job.FromExpression<ExecuteCommandJob>(j => j.Run(new TestCommand(), CancellationToken.None));

        // Act
        var retry = _provider.GetFilters(job).Select(f => f.Instance).OfType<AutomaticRetryAttribute>().Single();

        // Assert
        retry.Attempts.Should().Be(3);
        retry.OnAttemptsExceeded.Should().Be(AttemptsExceededAction.Fail);
    }

    [Fact]
    public void GetFilters_RecurringJob_ShouldFailWhenAttemptsRunOut()
    {
        // Arrange
        var job = Job.FromExpression<TestJob>(j => j.Run(CancellationToken.None));

        // Act
        var retry = _provider.GetFilters(job).Select(f => f.Instance).OfType<AutomaticRetryAttribute>().Single();

        // Assert
        retry.OnAttemptsExceeded.Should().Be(AttemptsExceededAction.Fail);
    }
}
