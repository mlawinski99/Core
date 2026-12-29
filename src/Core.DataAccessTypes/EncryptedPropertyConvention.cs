using Core.Encryption;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Core.DataAccessTypes;

internal sealed class EncryptedPropertyConvention(IEncryptor encryptor) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        var converter = new ValueConverter<string, string>(
            plainText => plainText == "" ? "" : encryptor.Encrypt(plainText),
            cipherText => cipherText == "" ? "" : encryptor.Decrypt(cipherText));

        var properties = modelBuilder.Metadata.GetEntityTypes()
            .SelectMany(e => e.GetDeclaredProperties())
            .Where(p => p.ClrType == typeof(string)
                     && p.PropertyInfo?.IsDefined(typeof(EncryptableAttribute), inherit: true) == true);

        foreach (var property in properties)
            property.Builder.HasConversion(converter);
    }
}
