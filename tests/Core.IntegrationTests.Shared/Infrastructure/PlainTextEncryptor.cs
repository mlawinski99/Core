using Core.Encryption;

namespace Core.IntegrationTests.Shared.Infrastructure;

// for contexts that must see values as stored
public class PlainTextEncryptor : IEncryptor
{
    public string Encrypt(string text) => text;
    public string Decrypt(string text) => text;
}
