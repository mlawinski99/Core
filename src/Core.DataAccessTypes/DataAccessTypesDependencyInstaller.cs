using Core.DateTimeProvider;
using Core.DomainEvents;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.DataAccessTypes;

internal static class DataAccessTypesDependencyInstaller
{
    public static IServiceCollection AddSharedDataAccessTypes(this IServiceCollection services)
    {
        services.AddDateProvider();
        services.TryAddScoped<DomainEventDispatcher>();

        services.AddScoped<IInterceptor, ExpectedVersionInterceptor>();
        services.AddScoped<IInterceptor, DomainEventInterceptor>();
        // adds history rows, so it must run before encryption
        services.AddScoped<IInterceptor, VersionableInterceptor>();
        services.AddScoped<IInterceptor, EncryptableInterceptor>();
        services.AddScoped<IInterceptor, AuditableInterceptor>();
        services.AddScoped<IInterceptor, SoftDeletableInterceptor>();

        return services;
    }

    public static IServiceCollection AddUnitOfWork<TContext>(this IServiceCollection services)
        where TContext : BaseDbContext
    {
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<TContext>());

        return services;
    }
}
