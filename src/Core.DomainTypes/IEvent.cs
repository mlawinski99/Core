namespace Core.DomainTypes;

public interface IEvent
{
    DateTime OccurredOnUtc { get; }
}
