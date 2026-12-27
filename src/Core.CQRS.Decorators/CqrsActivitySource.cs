using System.Diagnostics;

namespace Core.CQRS.Decorators;

internal static class CqrsActivitySource
{
    public const string Name = "Core.CQRS";

    public static readonly ActivitySource Instance = new(Name);
}
