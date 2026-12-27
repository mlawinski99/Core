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
public class EncryptableInterceptorTests(PostgresFixture postgresFixture) : IntegrationTestBase(postgresFixture)
{
    private TestDbContext _dbWithoutInterceptor = null!;

    protected override TestDbContext CreateDbContext() =>
        PostgresFixture.CreateDbContext(new EncryptableInterceptor(Encryptor));

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        _dbWithoutInterceptor = PostgresFixture.CreateDbContext();
    }

    public override async Task DisposeAsync()
    {
        if (_dbWithoutInterceptor is not null)
            await _dbWithoutInterceptor.DisposeAsync();

        await base.DisposeAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavingChanges_WithEncryptableProperty_ShouldEncryptValue(bool useAsync)
    {
        // Arrange
        var entity = new EncryptableEntity
        {
            Name = "Test",
            Secret = "secret"
        };

        // Act
        Db.EncryptableEntities.Add(entity);
        if (useAsync) await Db.SaveChangesAsync();
        else Db.SaveChanges();

        // Assert
        var rawEntity = await _dbWithoutInterceptor.EncryptableEntities
            .AsNoTracking()
            .FirstAsync(e => e.Id == entity.Id);

        rawEntity.Secret.Should().Be("encryptedsecret");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Loading_WithEncryptableProperty_ShouldDecryptValue(bool useAsync)
    {
        // Arrange
        var entity = new EncryptableEntity
        {
            Name = "Test",
            Secret = "secret"
        };
        Db.EncryptableEntities.Add(entity);
        if (useAsync) await Db.SaveChangesAsync();
        else Db.SaveChanges();

        // Act
        var loadedEntity = await Db.EncryptableEntities
            .AsNoTracking()
            .FirstAsync(e => e.Id == entity.Id);

        // Assert
        loadedEntity.Secret.Should().Be("secret");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavingChanges_WithNonEncryptableProperty_ShouldNotEncrypt(bool useAsync)
    {
        // Arrange
        var entity = new EncryptableEntity
        {
            Name = "name",
            Secret = "secret"
        };

        // Act
        Db.EncryptableEntities.Add(entity);
        if (useAsync) await Db.SaveChangesAsync();
        else Db.SaveChanges();

        // Assert
        var rawEntity = await _dbWithoutInterceptor.EncryptableEntities
            .AsNoTracking()
            .FirstAsync(e => e.Id == entity.Id);

        rawEntity.Name.Should().Be("name");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavingChanges_WithEmptyEncryptableProperty_ShouldNotEncrypt(bool useAsync)
    {
        // Arrange
        var entity = new EncryptableEntity
        {
            Name = "Test",
            Secret = ""
        };

        // Act
        Db.EncryptableEntities.Add(entity);
        if (useAsync) await Db.SaveChangesAsync();
        else Db.SaveChanges();

        // Assert
        var rawEntity = await _dbWithoutInterceptor.EncryptableEntities
            .AsNoTracking()
            .FirstAsync(e => e.Id == entity.Id);

        rawEntity.Secret.Should().Be("");
    }

    [Fact]
    public async Task SavingChanges_WithVersionableEntity_ShouldEncryptHistoryRow()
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
        db.ChangeTracker.Clear();
        var loaded = await db.VersionableEntities.SingleAsync(e => e.Id == entity.Id);

        // Act
        loaded.Secret = "new";
        await db.SaveChangesAsync();

        // Assert
        var saved = await _dbWithoutInterceptor.VersionableEntities.SingleAsync(e => e.Id == entity.Id);
        var history = await _dbWithoutInterceptor.VersionableEntities.SingleAsync(e => e.VersionGroupId == entity.Id && e.Id != entity.Id);

        saved.Secret.Should().Be(Encryptor.Encrypt("new"));
        history.Secret.Should().Be(Encryptor.Encrypt("old"));
    }
}
