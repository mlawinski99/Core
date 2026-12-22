namespace Core.BackgroundJobs.Attributes;

[AttributeUsage(AttributeTargets.Class)]
public sealed class DisallowConcurrentExecutionAttribute : Attribute
{
    public DisallowConcurrentExecutionAttribute(int timeoutSeconds = 60, string? key = null)
    {
        if (timeoutSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), timeoutSeconds, "Timeout must not be negative");

        TimeoutSeconds = timeoutSeconds;
        Key = key;
    }

    public int TimeoutSeconds { get; }

    // command jobs only: the command property to lock on, e.g. the aggregate id; null locks the whole command type
    public string? Key { get; }
}
