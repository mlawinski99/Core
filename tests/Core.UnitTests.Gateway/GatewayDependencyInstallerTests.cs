using Core.Gateway;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using Yarp.ReverseProxy.Configuration;

namespace Core.UnitTests.Gateway;

public class GatewayDependencyInstallerTests : IDisposable
{
    private readonly DirectoryInfo _contentRoot = Directory.CreateTempSubdirectory();
    private readonly WebApplicationBuilder _builder;

    public GatewayDependencyInstallerTests()
    {
        File.WriteAllText(Path.Combine(_contentRoot.FullName, "gateway.json"), """
            { "Gateway": { "Routes": { "orders": { "ClusterId": "api", "Match": { "Path": "/orders" } } } } }
            """);

        _builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _contentRoot.FullName });
        _builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gateway:Clusters:api:Destinations:first:Address"] = "http://localhost",
            ["Keycloak:Authority"] = "https://keycloak/realms/test",
            ["Keycloak:Audience"] = "gateway"
        });
    }

    public void Dispose() => _contentRoot.Delete(recursive: true);

    [Fact]
    public async Task AddGateway_WithRoutesInFile_ShouldCombineThemWithConfiguredAddresses()
    {
        // Arrange
        _builder.AddGateway();

        // Act
        await using var app = _builder.Build();

        // Assert
        var proxyConfig = app.Services.GetRequiredService<IProxyConfigProvider>().GetConfig();

        proxyConfig.Routes.Should().ContainSingle().Which.ClusterId.Should().Be("api");
        proxyConfig.Clusters.Should().ContainSingle()
            .Which.Destinations!["first"].Address.Should().Be("http://localhost");
    }

    [Fact]
    public async Task AddGateway_WithValidConfiguration_ShouldValidateTokensAgainstKeycloak()
    {
        // Arrange
        _builder.Configuration["Keycloak:Authority"] = "http://keycloak/realms/test";
        _builder.Configuration["Keycloak:RequireHttpsMetadata"] = "false";
        _builder.AddGateway();
        await using var app = _builder.Build();

        // Act
        app.Services.GetRequiredService<IStartupValidator>().Validate();

        // Assert
        var options = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        options.Authority.Should().Be("http://keycloak/realms/test");
        options.Audience.Should().Be("gateway");
        options.RequireHttpsMetadata.Should().BeFalse();
    }

    [Theory]
    [InlineData("Keycloak:Authority", null)]
    [InlineData("Keycloak:Authority", "/realms/test")]
    // http needs RequireHttpsMetadata set to false
    [InlineData("Keycloak:Authority", "http://keycloak/realms/test")]
    [InlineData("Keycloak:Audience", null)]
    public async Task AddGateway_WithInvalidKeycloakSetting_ShouldFailStartupValidation(string key, string? value)
    {
        // Arrange
        _builder.Configuration[key] = value;
        _builder.AddGateway();
        await using var app = _builder.Build();

        // Act
        var act = () => app.Services.GetRequiredService<IStartupValidator>().Validate();

        // Assert
        act.Should().Throw<OptionsValidationException>().WithMessage($"*{key}*");
    }
}
