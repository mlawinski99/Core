using System.Diagnostics;
using Core.CQRS;
using Core.CQRS.Decorators;
using Core.ResultPattern;
using Core.Tests.Shared;
using Microsoft.Extensions.Logging;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Core.UnitTests.CQRS.Decorators;

public class LoggingRequestDecoratorTests
{
    private readonly TestLogger<LoggingRequestDecorator<TestCommand, Result>> _commandLogger = new();

    private readonly TestLogger<LoggingRequestDecorator<TestQuery, Result<int>>> _queryLogger = new();

    [Fact]
    public async Task Handle_ShouldLogBeforeAndAfterExecution()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success);
        var decorator = new LoggingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        _commandLogger.Entries.Count(e => e.Level == LogLevel.Information).Should().Be(2);
    }

    [Fact]
    public async Task Handle_WithQuery_ShouldLogBeforeAndAfterExecution()
    {
        var handler = Substitute.For<IRequestHandler<TestQuery, Result<int>>>();
        handler.Handle(Arg.Any<TestQuery>(), Arg.Any<CancellationToken>()).Returns(Result<int>.Success(10));
        var decorator = new LoggingRequestDecorator<TestQuery, Result<int>>(handler, _queryLogger);

        await decorator.Handle(new TestQuery(5), CancellationToken.None);

        _queryLogger.Entries.Count(e => e.Level == LogLevel.Information).Should().Be(2);
    }

    [Fact]
    public async Task Handle_WhenResultIsFailure_ShouldLogWarningWithError()
    {
        // Arrange
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).Returns(Result.NotFound("not found"));
        var decorator = new LoggingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        // Act
        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        // Assert
        _commandLogger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Args.Contains("not found"));
    }

    [Fact]
    public async Task Handle_WhenResultIsFailure_ShouldMarkActivityAsError()
    {
        Activity? stoppedActivity = null;
        using var listener = new ActivityListener();
        listener.ShouldListenTo = source => source.Name == CqrsActivitySource.Name;
        listener.Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded;
        listener.ActivityStopped = activity => stoppedActivity = activity;
        ActivitySource.AddActivityListener(listener);

        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).Returns(Result.NotFound("error"));
        var decorator = new LoggingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        stoppedActivity!.Status.Should().Be(ActivityStatusCode.Error);
        stoppedActivity.StatusDescription.Should().Be("error");
    }

    [Fact]
    public async Task Handle_WhenResultIsSuccess_ShouldLeaveActivityStatusUnset()
    {
        Activity? stoppedActivity = null;
        using var listener = new ActivityListener();
        listener.ShouldListenTo = source => source.Name == CqrsActivitySource.Name;
        listener.Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded;
        listener.ActivityStopped = activity => stoppedActivity = activity;
        ActivitySource.AddActivityListener(listener);

        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success);
        var decorator = new LoggingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        stoppedActivity!.Status.Should().Be(ActivityStatusCode.Unset);
    }
}
