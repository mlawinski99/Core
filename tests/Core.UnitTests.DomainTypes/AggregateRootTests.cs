using Core.DomainTypes;
using FluentAssertions;
using Xunit;

namespace Core.UnitTests.DomainTypes;

public class AggregateRootTests
{
    [Fact]
    public void AddEvent_WithMixedEvents_ShouldKeepRaiseOrder()
    {
        // Arrange
        var aggregate = new TestAggregate();
        var now = DateTime.UtcNow;
        var first = new TestDomainEvent(now);
        var second = new TestIntegrationEvent(now.AddSeconds(1));
        var third = new TestDomainEvent(now.AddSeconds(2));

        // Act
        aggregate.Raise(first);
        aggregate.Raise(second);
        aggregate.Raise(third);

        // Assert
        aggregate.Events.Should().Equal(first, second, third);
    }

    [Fact]
    public void AddEvent_WithEventImplementingBothKinds_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var aggregate = new TestAggregate();

        // Act
        var act = () => aggregate.Raise(new AmbiguousEvent(DateTime.UtcNow));

        // Assert
        act.Should().Throw<InvalidOperationException>();
        aggregate.Events.Should().BeEmpty();
    }

    [Fact]
    public void ClearEvents_WithIntegrationEvents_ShouldKeepDomainEventsInOrder()
    {
        // Arrange
        var aggregate = new TestAggregate();
        var now = DateTime.UtcNow;
        var first = new TestDomainEvent(now);
        var third = new TestDomainEvent(now.AddSeconds(2));
        aggregate.Raise(first);
        aggregate.Raise(new TestIntegrationEvent(now.AddSeconds(1)));
        aggregate.Raise(third);
        aggregate.Raise(new TestIntegrationEvent(now.AddSeconds(3)));

        // Act
        aggregate.ClearEvents<IIntegrationEvent>();

        // Assert
        aggregate.Events.Should().Equal(first, third);
    }

    [Fact]
    public void ClearEvents_WithDomainEvents_ShouldKeepIntegrationEventsInOrder()
    {
        // Arrange
        var aggregate = new TestAggregate();
        var now = DateTime.UtcNow;
        var second = new TestIntegrationEvent(now.AddSeconds(1));
        var fourth = new TestIntegrationEvent(now.AddSeconds(3));
        aggregate.Raise(new TestDomainEvent(now));
        aggregate.Raise(second);
        aggregate.Raise(new TestDomainEvent(now.AddSeconds(2)));
        aggregate.Raise(fourth);

        // Act
        aggregate.ClearEvents<IDomainEvent>();

        // Assert
        aggregate.Events.Should().Equal(second, fourth);
    }
}
