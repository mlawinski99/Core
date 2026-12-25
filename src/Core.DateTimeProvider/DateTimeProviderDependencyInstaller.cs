using Microsoft.Extensions.DependencyInjection;

namespace Core.DateTimeProvider;

internal static class DateTimeProviderDependencyInstaller
{
    public static IServiceCollection AddDateProvider(this IServiceCollection services)
    {
        services.AddScoped<IDateTimeProvider, DateTimeProvider>();

        return services;
    }
}
