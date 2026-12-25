using Microsoft.Extensions.DependencyInjection;

namespace Core.Logger;

internal static class LoggerDependencyInstaller
{
    public static IServiceCollection AddAppLogger(
        this IServiceCollection services)
    {
        services.AddSingleton(typeof(IAppLogger<>), typeof(AppLogger<>));

        return services;
    }
}
