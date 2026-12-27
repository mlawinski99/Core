using Core.Bootstrap;
using Core.IntegrationTests.Shared.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Core.InfrastructureTests.Bootstrap;

public class SinglePartTests
{
    public static TheoryData<string, Action<CoreBuilder>> Parts => new()
    {
        { "data access", core => core.AddDataAccess<TestDbContext>() },
        { "background jobs", core => core.AddBackgroundJobs() },
        { "caching", core => core.AddCaching() },
        { "kafka consumer", core => core.AddKafkaConsumer() },
        { "permissions", core => core.AddPermissions<TestDbContext>() },
        { "storage", core => core.AddStorage<TestDbContext>() },
        { "outbox", core => core.AddOutbox<TestDbContext>() },
        { "identity", core => core.AddIdentity() },
        { "keycloak sync", core => core.AddKeycloakSync<TestDbContext>() }
    };

    // the container is validated on build, so a part that misses a dependency fails here
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task AddCore_WithSinglePart_ShouldBuild(string part, Action<CoreBuilder> addPart)
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration["ConnectionStrings:Hangfire"] = "Host=localhost";
        builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql("Host=localhost"));
        builder.AddCore(typeof(SinglePartTests).Assembly, addPart);

        // Act
        await using var app = builder.Build();

        // Assert
        app.Services.Should().NotBeNull($"{part} must bring everything it needs");
    }
}
