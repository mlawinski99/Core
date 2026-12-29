using Core.DataAccessTypes;
using Core.Encryption;
using Core.IntegrationTests.Shared;
using Core.IntegrationTests.Shared.Fixtures;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.IntegrationTests.Shared.Infrastructure.TestEntities;
using Core.Logger;
using Core.RequestContext;
using Core.Tests.Shared;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.InfrastructureTests.DataAccessTypes;

[Collection("DataAccessTypesTest")]
public class EncryptedPropertyConventionTests(PostgresFixture postgresFixture) : IntegrationTestBase(postgresFixture)
{
    private TestDbContext _dbWithoutEncryption = null!;

    protected override TestDbContext CreateDbContext() => PostgresFixture.CreateEncryptedDbContext(Encryptor);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        _dbWithoutEncryption = PostgresFixture.CreateDbContext();
    }

    public override async Task DisposeAsync()
    {
        if (_dbWithoutEncryption is not null)
            await _dbWithoutEncryption.DisposeAsync();

        await base.DisposeAsync();
    }

    [Fact]
    public async Task SaveChangesAsync_WithEncryptableProperty_ShouldEncryptOnlyThatProperty()
    {
        // Arrange
        var entity = new EncryptableEntity { Name = "name", Secret = "secret" };
        Db.EncryptableEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var saved = await _dbWithoutEncryption.EncryptableEntities.SingleAsync(e => e.Id == entity.Id);

        saved.Name.Should().Be("name");
        saved.Secret.Should().Be(Encryptor.Encrypt("secret"));
    }

    [Fact]
    public async Task SaveChangesAsync_WithEmptyEncryptableProperty_ShouldNotEncrypt()
    {
        // Arrange
        var entity = new EncryptableEntity { Name = "Test", Secret = "" };
        Db.EncryptableEntities.Add(entity);

        // Act
        await Db.SaveChangesAsync();

        // Assert
        var saved = await _dbWithoutEncryption.EncryptableEntities.SingleAsync(e => e.Id == entity.Id);

        saved.Secret.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveChangesAsync_WithEntitySavedTwice_ShouldEncryptOnceAndKeepPlainValueInMemory()
    {
        // Arrange
        var entity = new EncryptableEntity { Name = "Original", Secret = "secret" };
        Db.EncryptableEntities.Add(entity);
        await Db.SaveChangesAsync();

        // Act
        entity.Name = "Updated";
        await Db.SaveChangesAsync();

        // Assert
        var saved = await _dbWithoutEncryption.EncryptableEntities.SingleAsync(e => e.Id == entity.Id);

        saved.Name.Should().Be("Updated");
        saved.Secret.Should().Be(Encryptor.Encrypt("secret"));
        entity.Secret.Should().Be("secret");
    }

    [Theory]
    [InlineData("secret")]
    [InlineData("")]
    public async Task Query_WithPlainValue_ShouldFindAndDecryptEntity(string secret)
    {
        // Arrange
        var stored = secret == "" ? "" : Encryptor.Encrypt(secret);
        var entity = new EncryptableEntity { Name = "Test", Secret = stored };
        _dbWithoutEncryption.EncryptableEntities.Add(entity);
        await _dbWithoutEncryption.SaveChangesAsync();

        // Act
        var found = await Db.EncryptableEntities.SingleOrDefaultAsync(e => e.Id == entity.Id && e.Secret == secret);

        // Assert
        found.Should().NotBeNull();
        found.Secret.Should().Be(secret);
    }

    [Fact]
    public async Task SaveChangesAsync_WithVersionableEntity_ShouldEncryptHistoryRow()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddDbContext<TestDbContext>(o => o.UseNpgsql(PostgresFixture.ConnectionString));
        services.AddSharedDataAccessTypes();
        services.AddSingleton<IEncryptor>(Encryptor);
        services.AddSingleton<IUserProvider>(UserProvider);
        services.AddSingleton<IExpectedVersionProvider>(ExpectedVersionProvider);
        services.AddSingleton(typeof(IAppLogger<>), typeof(TestLogger<>));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        var entity = new VersionableEntity { Name = "Test", Secret = "old" };
        db.Add(entity);
        await db.SaveChangesAsync();

        // Act
        entity.Secret = "new";
        await db.SaveChangesAsync();

        // Assert
        var saved = await _dbWithoutEncryption.VersionableEntities.SingleAsync(e => e.Id == entity.Id);
        var history = await _dbWithoutEncryption.VersionableEntities.SingleAsync(e => e.VersionGroupId == entity.Id && e.Id != entity.Id);

        saved.Secret.Should().Be(Encryptor.Encrypt("new"));
        history.Secret.Should().Be(Encryptor.Encrypt("old"));
    }
}
