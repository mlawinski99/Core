using Core.DomainEvents;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.UnitTests.DomainEvents;

public class DomainEventDispatcherTests
{
    private static readonly string[] SlowThenFast = [nameof(SlowHandler), nameof(FastHandler)];

    [Fact]
    public async Task Dispatch_WithMultipleHandlers_ShouldInvokeEachAfterThePreviousFinished()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<HandlerCalls>();
        services.AddScoped<IDomainEventHandler<TwoHandlersEvent>, SlowHandler>();
        services.AddScoped<IDomainEventHandler<TwoHandlersEvent>, FastHandler>();
        var serviceProvider = services.BuildServiceProvider();

        using var scope = serviceProvider.CreateScope();
        var calls = scope.ServiceProvider.GetRequiredService<HandlerCalls>();
        var dispatcher = new DomainEventDispatcher(scope.ServiceProvider);

        // Act
        await dispatcher.Dispatch(new TwoHandlersEvent(DateTime.UtcNow), CancellationToken.None);

        // Assert
        calls.Entries.Should().Equal(SlowThenFast);
    }

    [Fact]
    public async Task Dispatch_WithThrowingHandler_ShouldPropagateException()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddDomainEvents(typeof(FailingEventHandler).Assembly);
        var serviceProvider = services.BuildServiceProvider();

        using var scope = serviceProvider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<DomainEventDispatcher>();

        // Act
        var act = () => dispatcher.Dispatch(new FailingEvent(DateTime.UtcNow), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(FailingEventHandler.Message);
    }

    [Fact]
    public async Task Dispatch_WithoutHandlers_ShouldDoNothing()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddDomainEvents(typeof(UnhandledEvent).Assembly);
        var serviceProvider = services.BuildServiceProvider();

        using var scope = serviceProvider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<DomainEventDispatcher>();

        // Act
        var act = () => dispatcher.Dispatch(new UnhandledEvent(DateTime.UtcNow), CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }
}
