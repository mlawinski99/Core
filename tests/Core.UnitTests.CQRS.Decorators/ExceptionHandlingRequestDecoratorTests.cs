using Core.CQRS;
using Core.CQRS.Decorators;
using Core.DomainTypes;
using Core.ResultPattern;
using Core.Tests.Shared;
using Microsoft.Extensions.Logging;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Core.UnitTests.CQRS.Decorators;

public class ExceptionHandlingRequestDecoratorTests
{
    private readonly TestLogger<ExceptionHandlingRequestDecorator<TestCommand, Result>> _commandLogger = new();

    private readonly TestLogger<ExceptionHandlingRequestDecorator<TestQuery, Result<int>>> _queryLogger = new();

    [Fact]
    public async Task Handle_WhenCommandSucceeds_ShouldReturnResult()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success);
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        var result = await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenCommandThrows_ShouldReturnInternalError()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("test"));
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        var result = await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Code.Should().Be(ResultCode.InternalError);
        result.Error.Should().Be("Something went wrong");
    }

    [Fact]
    public async Task Handle_WhenCommandThrowsConcurrencyException_ShouldReturnConflict()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException());
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        var result = await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Code.Should().Be(ResultCode.Conflict);
    }

    [Fact]
    public async Task Handle_WhenCommandThrows_ShouldLogException()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        var exception = new InvalidOperationException("test exception");
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        _commandLogger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Exception == exception);
    }

    [Fact]
    public async Task Handle_WhenDomainExceptionThrown_ShouldReturnUnprocessableEntity()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DomainException("test"));
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        var result = await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Code.Should().Be(ResultCode.UnprocessableEntity);
        result.Error.Should().Be("test");
    }

    [Fact]
    public async Task Handle_WhenDomainExceptionThrown_ShouldLogWarning()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DomainException("test"));
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        _commandLogger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning);
        _commandLogger.Entries.Should().NotContain(e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldPropagateOperationCanceledException()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);
        var cancelledToken = new CancellationToken(canceled: true);

        var act = () => decorator.Handle(new TestCommand("test"), cancelledToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _commandLogger.Entries.Count(e => e.Level == LogLevel.Information).Should().Be(1);
        _commandLogger.Entries.Should().NotContain(e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Handle_WhenOperationCanceledButTokenNotCancelled_ShouldReturnInternalError()
    {
        var handler = Substitute.For<IRequestHandler<TestCommand, Result>>();
        handler.Handle(Arg.Any<TestCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());
        var decorator = new ExceptionHandlingRequestDecorator<TestCommand, Result>(handler, _commandLogger);

        var result = await decorator.Handle(new TestCommand("test"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Code.Should().Be(ResultCode.InternalError);
        _commandLogger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && e.Exception != null);
        _commandLogger.Entries.Should().NotContain(e => e.Level == LogLevel.Information);
    }

    [Fact]
    public async Task Handle_WhenQueryThrows_ShouldReturnInternalError()
    {
        var handler = Substitute.For<IRequestHandler<TestQuery, Result<int>>>();
        handler.Handle(Arg.Any<TestQuery>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("test"));
        var decorator = new ExceptionHandlingRequestDecorator<TestQuery, Result<int>>(handler, _queryLogger);

        var result = await decorator.Handle(new TestQuery(5), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Code.Should().Be(ResultCode.InternalError);
        result.Error.Should().Be("Something went wrong");
    }
}
