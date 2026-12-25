using Microsoft.Extensions.DependencyInjection;

namespace Core.Json;

internal static class JsonDependencyInstaller
{
    public static IServiceCollection AddJson(this IServiceCollection services)
    {
        services.AddSingleton<IJsonSerializer, JsonSerializer>();

        return services;
    }
}