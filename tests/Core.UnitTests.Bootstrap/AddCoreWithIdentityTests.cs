using System.Net;
using Core.Bootstrap;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Core.UnitTests.Bootstrap;

public class AddCoreWithIdentityTests
{
    private const string LoginEndpoint = "/api/users/login";

    private readonly WebApplicationBuilder _builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        EnvironmentName = Environments.Production,
        ApplicationName = typeof(AddCoreWithIdentityTests).Assembly.GetName().Name
    });

    public AddCoreWithIdentityTests()
    {
        _builder.WebHost.UseTestServer();
        _builder.Services.AddControllers();
    }

    [Fact]
    public async Task Login_WithoutIdentityPart_ShouldReturnNotFound()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreWithIdentityTests).Assembly);

        await using var app = _builder.Build();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        // Act
        var response = await app.GetTestClient().PostAsJsonAsync(LoginEndpoint, new { Username = "", Password = "" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Login_WithIdentityPart_ShouldReachValidatedHandler()
    {
        // Arrange
        _builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Keycloak:AuthServerUrl"] = "http://localhost",
            ["Keycloak:Realm"] = "realm",
            ["Keycloak:ClientId"] = "client",
            ["Keycloak:ClientSecret"] = "secret"
        });
        _builder.AddCore(typeof(AddCoreWithIdentityTests).Assembly, core => core.AddIdentity());

        await using var app = _builder.Build();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        // Act
        var response = await app.GetTestClient().PostAsJsonAsync(LoginEndpoint, new { Username = "", Password = "" });

        // Assert
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // written by the lib's own validator, so its handler is decorated
        body.Should().Contain("Username is required, Password is required");
    }
}
