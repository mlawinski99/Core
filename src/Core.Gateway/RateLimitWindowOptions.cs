namespace Core.Gateway;

internal class RateLimitWindowOptions
{
    public int PermitLimit { get; init; } = 100;
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
}
