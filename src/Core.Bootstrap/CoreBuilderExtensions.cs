using Core.BackgroundJobs;
using Core.Caching;
using Core.CQRS;
using Core.DataAccessTypes;
using Core.Encryption;
using Core.Identity.Context;
using Core.Identity.Controllers;
using Core.KafkaConsumer;
using Core.KafkaProducer;
using Core.Keycloak;
using Core.KeycloakSync;
using Core.Outbox;
using Core.Permissions;
using Core.Storage;
using FluentValidation;

namespace Core.Bootstrap;

public static class CoreBuilderExtensions
{
    public static CoreBuilder AddDataAccess<TContext>(this CoreBuilder core) where TContext : BaseDbContext
    {
        core.UseContext<TContext>();

        if (!core.TryAdd(CorePart.DataAccess))
            return core;

        core.Services.AddEncryption(core.Configuration);
        core.Services.AddSharedDataAccessTypes();
        core.Services.AddUnitOfWork<TContext>();

        return core;
    }

    public static CoreBuilder AddBackgroundJobs(this CoreBuilder core)
    {
        if (core.TryAdd(CorePart.BackgroundJobs))
            core.Services.AddBackgroundJobs(core.Configuration);

        return core;
    }

    public static CoreBuilder AddCaching(this CoreBuilder core)
    {
        if (core.TryAdd(CorePart.Caching))
            core.Services.AddCaching(core.Configuration);

        return core;
    }

    public static CoreBuilder AddKafkaConsumer(this CoreBuilder core)
    {
        if (core.TryAdd(CorePart.KafkaConsumer))
            core.Services.AddKafkaConsumer(core.Configuration);

        return core;
    }

    public static CoreBuilder AddPermissions<TContext>(this CoreBuilder core)
        where TContext : BaseDbContext, IPermissionContext
    {
        core.AddDataAccess<TContext>();

        if (core.TryAdd(CorePart.Permissions))
            core.Services.AddPermissions<TContext>();

        return core;
    }

    public static CoreBuilder AddStorage<TContext>(this CoreBuilder core) where TContext : BaseDbContext, IFileStore
    {
        core.AddDataAccess<TContext>();
        core.AddBackgroundJobs();

        if (core.TryAdd(CorePart.Storage))
            core.Services.AddStorage<TContext>(core.Configuration);

        return core;
    }

    public static CoreBuilder AddOutbox<TContext>(this CoreBuilder core)
        where TContext : BaseDbContext, IOutbox, IPermissionContext
    {
        // before the outbox: its interceptor must run after the data access ones
        core.AddDataAccess<TContext>();
        core.AddPermissions<TContext>();
        core.AddKafkaProducer();
        core.AddBackgroundJobs();

        if (core.TryAdd(CorePart.Outbox))
            core.Services.AddOutbox<TContext>(core.Configuration);

        return core;
    }

    public static CoreBuilder AddIdentity(this CoreBuilder core)
    {
        core.AddKeycloakClient();

        if (core.TryAdd(CorePart.Identity))
        {
            core.Services.AddCqrs(typeof(UsersController).Assembly);
            core.Services.AddValidatorsFromAssembly(typeof(UsersController).Assembly, includeInternalTypes: true);
        }

        return core;
    }

    public static CoreBuilder AddKeycloakSync<TContext>(this CoreBuilder core)
        where TContext : BaseDbContext, IUserContext, IKeycloakEventsContext
    {
        core.AddDataAccess<TContext>();
        core.AddKeycloakClient();
        core.AddBackgroundJobs();

        if (core.TryAdd(CorePart.KeycloakSync))
            core.Services.AddKeycloakUserSync<TContext>(core.Configuration);

        return core;
    }

    private static void AddKafkaProducer(this CoreBuilder core)
    {
        if (core.TryAdd(CorePart.KafkaProducer))
            core.Services.AddKafkaProducer(core.Configuration);
    }

    private static void AddKeycloakClient(this CoreBuilder core)
    {
        if (core.TryAdd(CorePart.KeycloakClient))
            core.Services.AddKeycloakService(core.Configuration);
    }
}
