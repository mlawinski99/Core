using Core.DomainEvents;
using Core.Tests.Shared;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.UnitTests.DomainEvents;

public class DomainEventsDependencyInstallerTests
{
    [Fact]
    public void AddDomainEvents_WithHandlerTakingRequestDispatcher_ShouldThrow()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var act = () => services.AddDomainEvents(typeof(CommandDispatchingEventHandler).Assembly);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{nameof(CommandDispatchingEventHandler)}*can't dispatch commands or queries*");
    }
}
