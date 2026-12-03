using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.DomainEvents;

public static class DomainEventsDependencyInstaller
{
    public static IServiceCollection AddDomainEvents(this IServiceCollection services, Assembly assembly)
    {
        var handlerType = typeof(IDomainEventHandler<>);

        services.Scan(scan => scan
            .FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(handlerType).Where(t => !t.IsGenericTypeDefinition), publicOnly: false)
            .AsImplementedInterfaces(t => t.IsGenericType && t.GetGenericTypeDefinition() == handlerType)
            .WithScopedLifetime());

        services.TryAddScoped<DomainEventDispatcher>();

        return services;
    }
}
