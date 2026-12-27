using Core.DataAccessTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Bootstrap;

public sealed class CoreBuilder
{
    private readonly HashSet<CorePart> _parts = [];

    // only AddCore creates it
    internal CoreBuilder(IServiceCollection services, IConfiguration configuration)
    {
        Services = services;
        Configuration = configuration;
    }

    internal IServiceCollection Services { get; }
    internal IConfiguration Configuration { get; }
    internal Type? ContextType { get; private set; }

    internal bool Has(CorePart part) => _parts.Contains(part);

    // false when the part is already added
    internal bool TryAdd(CorePart part) => _parts.Add(part);

    internal void UseContext<TContext>() where TContext : BaseDbContext
    {
        if (ContextType is not null && ContextType != typeof(TContext))
        {
            throw new InvalidOperationException(
                $"Core parts use both {ContextType.Name} and {typeof(TContext).Name}; use the same DbContext in every part");
        }

        ContextType = typeof(TContext);
    }
}
