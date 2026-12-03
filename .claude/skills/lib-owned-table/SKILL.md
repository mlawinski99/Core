---
name: lib-owned-table
description: Add a database table owned by a Core library (entity, configuration, DbSet interface, generic AddXxx<TContext>). Use when a library needs to persist its own data in the consumer's database.
---

# Lib-owned table

References: `src/Core.Storage` (`StoredFile`, `StoredFileConfiguration`, `IFileStore`, `StorageDependencyInstaller`) and `src/Core.Outbox` (`Entities/`, `Configurations/`, `IOutbox`).

1. Entity in `Entities/`: `sealed` class with `{ get; set; }` properties.
2. `IEntityTypeConfiguration<TEntity>` in `Configurations/`: table name, key, required columns, indexes, enum `HasConversion<string>()` (see `StoredFileConfiguration`).
3. Interface with the `DbSet`s, implemented by the consumer's DbContext:
   ```csharp
   public interface IFileStore
   {
       DbSet<StoredFile> StoredFiles { get; set; }
   }
   ```
4. Generic installer that maps the interface to the consumer's context:
   ```csharp
   public static IServiceCollection AddStorage<TContext>(this IServiceCollection services, IConfiguration configuration)
       where TContext : DbContext, IFileStore
   {
       services.AddScoped<IFileStore>(sp => sp.GetRequiredService<TContext>());
   ```
5. No migrations in Core: the consumer applies the configuration and owns its migrations. Note the new table/columns in the PR so consumers can add a migration.
6. Infrastructure test against Postgres in `tests/Core.InfrastructureTests.<Lib>`: add the `DbSet` and configuration to `tests/Core.IntegrationTests.Shared/Infrastructure/TestDbContext.cs`, use `PostgresFixture` via `ICollectionFixture`, and clean the table in `InitializeAsync`/`DisposeAsync` (see `tests/Core.InfrastructureTests.Storage/MarkUploadedFilesJobTests.cs`).
