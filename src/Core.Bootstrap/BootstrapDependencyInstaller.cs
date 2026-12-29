using System.Reflection;
using Core.CQRS;
using Core.CQRS.Decorators;
using Core.DateTimeProvider;
using Core.DomainEvents;
using Core.Identity.Controllers;
using Core.Json;
using Core.Logger;
using Core.Observability;
using Core.Outbox.Controllers;
using Core.RequestContext;
using Core.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Core.Bootstrap;

public static class BootstrapDependencyInstaller
{
    public static IHostApplicationBuilder AddCore(
        this IHostApplicationBuilder builder, Assembly appAssembly, Action<CoreBuilder>? configure = null)
        => builder.AddCore([appAssembly], configure);

    public static IHostApplicationBuilder AddCore(
        this IHostApplicationBuilder builder, IReadOnlyCollection<Assembly> appAssemblies, Action<CoreBuilder>? configure = null)
    {
        var core = new CoreBuilder(builder.Services, builder.Configuration);

        if (!builder.Properties.TryAdd(typeof(CoreBuilder), core))
            throw new InvalidOperationException("AddCore was already called; call it once and add every part in that call");

        builder.AddObservability(builder.Environment.ApplicationName, CqrsActivitySource.Name);

        builder.Services.AddAppLogger();
        builder.Services.AddJson();
        builder.Services.AddDateProvider();
        builder.Services.AddRequestContext();
        builder.Services.AddValidation();
        builder.Services.AddValidatorsFromAssemblies(appAssemblies, includeInternalTypes: true);

        foreach (var appAssembly in appAssemblies.Distinct())
        {
            builder.Services.AddCqrs(appAssembly);
            builder.Services.AddDomainEvents(appAssembly);
        }

        configure?.Invoke(core);

        // last, because only handlers registered before it are decorated
        builder.Services.AddCqrsDecorators(
            withTransactions: core.Has(CorePart.DataAccess),
            withCaching: core.Has(CorePart.Caching));

        builder.Services.Configure<MvcOptions>(o => o.Conventions.Add(new UnusedControllersConvention(GetUnusedAssemblies(core))));

        builder.ConfigureContainer(
            new DefaultServiceProviderFactory(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }),
            services => EnsureContextRegistered(services, core.ContextType));

        return builder;
    }

    private static List<Assembly> GetUnusedAssemblies(CoreBuilder core)
    {
        var assemblies = new List<Assembly>();

        if (!core.Has(CorePart.Identity))
            assemblies.Add(typeof(UsersController).Assembly);

        if (!core.Has(CorePart.Outbox))
            assemblies.Add(typeof(OutboxController).Assembly);

        return assemblies;
    }

    // runs when the host is built, so AddDbContext may also come after AddCore
    private static void EnsureContextRegistered(IServiceCollection services, Type? contextType)
    {
        if (contextType is not null && services.All(d => d.ServiceType != contextType))
        {
            throw new InvalidOperationException(
                $"{contextType.Name} is used by AddCore but isn't registered; call services.AddDbContext<{contextType.Name}>(...)");
        }
    }
}
