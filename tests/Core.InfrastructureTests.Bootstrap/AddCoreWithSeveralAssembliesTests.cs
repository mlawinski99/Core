using Core.Bootstrap;
using Core.CQRS;
using Core.Encryption;
using Core.IntegrationTests.Shared.Infrastructure;
using Core.ResultPattern;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Core.InfrastructureTests.Bootstrap;

public class AddCoreWithSeveralAssembliesTests
{
    [Fact]
    public async Task AddCore_WithSeveralAssemblies_ShouldRegisterAndDecorateHandlersOfEach()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Services.AddDbContext<TestDbContext>(o => o.UseNpgsql("Host=localhost"));
        builder.Services.AddSingleton<IEncryptor, PlainTextEncryptor>();
        builder.AddCore([typeof(RenameEntityCommand).Assembly, typeof(OtherAssemblyCommand).Assembly]);
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act
        var valid = await dispatcher.Dispatch(new OtherAssemblyCommand("name"));
        var invalid = await dispatcher.Dispatch(new OtherAssemblyCommand(""));

        // Assert
        var firstAssemblyHandler = scope.ServiceProvider.GetService<ICommandHandler<RenameEntityCommand, Result>>();

        firstAssemblyHandler.Should().NotBeNull();
        valid.IsSuccess.Should().BeTrue();
        invalid.Error.Should().Be(OtherAssemblyCommandValidator.NameRequired);
    }
}
