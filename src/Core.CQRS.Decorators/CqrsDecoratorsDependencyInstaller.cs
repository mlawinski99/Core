using Microsoft.Extensions.DependencyInjection;

namespace Core.CQRS.Decorators;

internal static class CqrsDecoratorsDependencyInstaller
{
    public static IServiceCollection AddCqrsDecorators(
        this IServiceCollection services, bool withTransactions = true, bool withCaching = true)
    {
        services.RegisterCommandDecorators(withTransactions);
        services.RegisterQueryDecorators(withCaching);

        return services;
    }

    private static void RegisterCommandDecorators(this IServiceCollection services, bool withTransactions)
    {
        if (withTransactions)
            services.TryDecorate(typeof(ICommandHandler<,>), typeof(TransactionCommandDecorator<,>));

        services.TryDecorate(typeof(ICommandHandler<,>), typeof(ValidationCommandDecorator<,>));
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(ExceptionHandlingCommandDecorator<,>));
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(LoggingCommandDecorator<,>));
    }

    private static void RegisterQueryDecorators(this IServiceCollection services, bool withCaching)
    {
        if (withCaching)
            services.TryDecorate(typeof(IQueryHandler<,>), typeof(CachingQueryDecorator<,>));

        services.TryDecorate(typeof(IQueryHandler<,>), typeof(ValidationQueryDecorator<,>));
        services.TryDecorate(typeof(IQueryHandler<,>), typeof(ExceptionHandlingQueryDecorator<,>));
        services.TryDecorate(typeof(IQueryHandler<,>), typeof(LoggingQueryDecorator<,>));
    }
}