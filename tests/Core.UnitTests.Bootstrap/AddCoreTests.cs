using Core.Bootstrap;
using Core.Caching;
using Core.CQRS;
using Core.CQRS.Decorators;
using Core.DomainEvents;
using Core.Logger;
using Core.ResultPattern;
using Core.Tests.Shared;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using NSubstitute;
using Xunit;

namespace Core.UnitTests.Bootstrap;

public class AddCoreTests
{
    private readonly WebApplicationBuilder _builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        EnvironmentName = Environments.Production,
        ApplicationName = typeof(AddCoreTests).Assembly.GetName().Name
    });

    public AddCoreTests()
    {
        _builder.WebHost.UseTestServer();
    }

    [Fact]
    public async Task AddCore_WithOnlyBase_ShouldStartAndValidateAndLogCommands()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly);
        _builder.Services.AddSingleton(typeof(IAppLogger<>), typeof(TestLogger<>));

        await using var app = _builder.Build();
        await app.StartAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act
        var valid = await dispatcher.Dispatch(new TestCommand("name"));
        var invalid = await dispatcher.Dispatch(new TestCommand(""));

        // Assert
        var logger = (TestLogger<LoggingRequestDecorator<TestCommand, Result>>)app.Services
            .GetRequiredService<IAppLogger<LoggingRequestDecorator<TestCommand, Result>>>();

        valid.IsSuccess.Should().BeTrue();
        invalid.Code.Should().Be(ResultCode.BadRequest);
        invalid.Error.Should().Be(TestCommandValidator.NameRequired);
        logger.Entries.Should().NotBeEmpty();
    }

    [Fact]
    public async Task AddCore_WithoutCaching_ShouldRunCacheableQuery()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly);

        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act
        var result = await dispatcher.Dispatch(new CacheableQuery(5));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be(5);
    }

    [Fact]
    public async Task AddCore_WithCaching_ShouldReturnCachedQueryResult()
    {
        // Arrange
        var cacheService = Substitute.For<ICacheService>();
        cacheService.Get<Result<int>>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<int>.Success(10));

        _builder.AddCore(typeof(AddCoreTests).Assembly, core => core.AddCaching());
        _builder.Services.AddSingleton(cacheService);

        await using var app = _builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        // Act
        var result = await dispatcher.Dispatch(new CacheableQuery(5));

        // Assert
        result.Data.Should().Be(10);
    }

    [Fact]
    public void AddCore_WhenCalledTwice_ShouldThrow()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly);

        // Act
        var act = () => _builder.AddCore(typeof(AddCoreTests).Assembly);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*call it once*");
    }

    // until support for multiple contexts
    [Fact]
    public void AddCore_WithTwoContexts_ShouldThrow()
    {
        // Act
        var act = () => _builder.AddCore(typeof(AddCoreTests).Assembly, core => core
            .AddDataAccess<FirstDbContext>()
            .AddDataAccess<SecondDbContext>());

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*FirstDbContext and SecondDbContext*same DbContext*");
    }

    [Fact]
    public void AddCore_WithoutRegisteredContext_ShouldThrowOnBuild()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly, core => core.AddDataAccess<FirstDbContext>());

        // Act
        var act = () => _builder.Build();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*call services.AddDbContext<FirstDbContext>*");
    }

    [Fact]
    public async Task AddCore_WithContextRegisteredAfterIt_ShouldBuild()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly, core => core.AddDataAccess<FirstDbContext>());
        _builder.Services.AddDbContext<FirstDbContext>();

        // Act
        await using var app = _builder.Build();

        // Assert
        app.Services.Should().NotBeNull();
    }

    [Fact]
    public void AddCore_WithMissingDependency_ShouldThrowOnBuild()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly);
        _builder.Services.AddScoped<ServiceWithDependency>();

        // Act
        var act = () => _builder.Build();

        // Assert
        act.Should().Throw<AggregateException>().WithMessage($"*{nameof(Dependency)}*");
    }

    [Fact]
    public void AddCore_WithScopedServiceInSingleton_ShouldThrowOnBuild()
    {
        // Arrange
        _builder.AddCore(typeof(AddCoreTests).Assembly);
        _builder.Services.AddScoped<Dependency>();
        _builder.Services.AddSingleton<ServiceWithDependency>();

        // Act
        var act = () => _builder.Build();

        // Assert
        act.Should().Throw<AggregateException>().WithMessage("*scoped service*singleton*");
    }

    private class Dependency;

    private class ServiceWithDependency(Dependency dependency)
    {
        public Dependency Dependency { get; } = dependency;
    }
}
