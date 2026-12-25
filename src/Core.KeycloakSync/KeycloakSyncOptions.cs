namespace Core.KeycloakSync;

internal class KeycloakSyncOptions
{
    public const string SectionName = "KeycloakSync";

    public string Cron { get; init; } = "*/5 * * * *";
}
