namespace Core.Gateway;

internal class GatewayAuthenticationOptions
{
    public const string SectionName = "Keycloak";

    public required string Authority { get; init; }
    public required string Audience { get; init; }
    public bool RequireHttpsMetadata { get; init; } = true;
}
