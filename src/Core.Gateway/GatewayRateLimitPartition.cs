namespace Core.Gateway;

internal record GatewayRateLimitPartition(string Key, RateLimitWindowOptions Window);