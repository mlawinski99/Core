using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.DateTimeProvider;

internal static class DateTimeProviderDependencyInstaller
{
    public static IServiceCollection AddDateProvider(this IServiceCollection services)
    {
        services.TryAddScoped<IDateTimeProvider, DateTimeProvider>();

        return services;
    }
}
