using Core.DomainTypes;

namespace Core.UnitTests.DomainEvents;

public record UnhandledEvent(DateTime OccurredOnUtc) : IDomainEvent;
