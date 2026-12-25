using System.Reflection;
using Core.CQRS;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.DomainEvents;

internal static class DomainEventsDependencyInstaller
{
    public static IServiceCollection AddDomainEvents(this IServiceCollection services, Assembly assembly)
    {
        var handlerType = typeof(IDomainEventHandler<>);
        var registeredBefore = services.Count;

        services.Scan(scan => scan
            .FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(handlerType).Where(t => !t.IsGenericTypeDefinition), publicOnly: false)
            .AsImplementedInterfaces(t => t.IsGenericType && t.GetGenericTypeDefinition() == handlerType)
            .WithScopedLifetime());

        var invalidHandler = services
            .Skip(registeredBefore)
            .Select(d => d.ImplementationType!)
            .FirstOrDefault(t => t.GetConstructors()
                .Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IRequestDispatcher))));

        if (invalidHandler is not null)
        {
            throw new InvalidOperationException(
                $"{invalidHandler.FullName} takes {nameof(IRequestDispatcher)}; domain event handlers can't dispatch commands or queries");
        }

        services.TryAddScoped<DomainEventDispatcher>();

        return services;
    }
}
