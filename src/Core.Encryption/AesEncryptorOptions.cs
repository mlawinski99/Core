namespace Core.Encryption;

internal class AesEncryptorOptions
{
    public const string SectionName = "Encryption";

    public required string Key { get; init; }
}