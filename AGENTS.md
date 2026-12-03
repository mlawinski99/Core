# Core

Reusable .NET 10 libraries (`src/Core.*`) with tests in `tests/`. Rules and patterns below; no code tour.

Older code predates some rules (explicit constructors, public implementations, tests without AAA comments or `_Should` naming, jobs without the chunked pattern). Follow the rules in new and touched code; don't rewrite old code just to conform.

## Stack

- .NET 10 (SDK 10.0.404), solution `Core.slnx`, 28 libraries in `src/Core.*`, package versions only in `Directory.Packages.props`
- Library repo: no app host, no frontend, no compose file
- CI: Azure Pipelines in `devops/` (`ci.yml` with `build-validation.yml`, `lint-security.yml`, `core-tests.yml`)
- Tests: xUnit, FluentAssertions, Testcontainers (needs Docker)

## Architecture (must follow)

- Dependency direction over three levels; references go down or sideways only, never up, no cycles:
  - base: DomainTypes, ResultPattern, Extensions, Json, Logger, DateTimeProvider, Encryption, Pager, Validation, CQRS
  - infrastructure: RequestContext, DataAccessTypes, Caching, Web, BackgroundJobs, KafkaConsumer, KafkaProducer, Keycloak, Observability, DomainEvents
  - feature libraries: Identity, Permissions, Storage, Outbox, KeycloakSync, CQRS.Decorators, Gateway
- Base libraries have no ASP.NET Core, EF or Hangfire references
- Business logic lives in command and query handlers inside each library
- Config: options plus `ValidateOnStart`; the consumer supplies config; secrets are never committed
- Migrations: Core has no EF migrations; the consumer owns its migrations. `Core.Migrator` runs ordered `.sql` scripts once each and records them in `MigrationHistory`. Never edit a script that has already run; add a new one

## Commands (always use these)

```sh
dotnet restore Core.slnx
dotnet build Core.slnx -c Release --no-restore
dotnet format Core.slnx --verify-no-changes --no-restore      # must pass
dotnet test Core.slnx -c Release --no-build                   # all tests
dotnet test Core.slnx -c Release --no-build --filter "FullyQualifiedName~Core.UnitTests"
dotnet test Core.slnx -c Release --no-build --filter "FullyQualifiedName~Core.IntegrationTests"
dotnet test Core.slnx -c Release --no-build --filter "FullyQualifiedName~Core.InfrastructureTests"
dotnet test tests/<Project> -c Release --no-build             # one project
dotnet test tests/<Project> -c Release --no-build --filter "FullyQualifiedName~Class.Method"   # one test
```

- Architecture tests: none yet
- Run locally: not applicable (library repo)

## Testing

- TDD: failing test first. Every bug fix gets a regression test. Acceptance tests from the issue are never deleted, skipped or loosened
- `tests/Core.UnitTests.<Lib>`: no containers
- `tests/Core.IntegrationTests.<Lib>`: API end to end against real Postgres with fake auth and users (`UsersApiFixture`, `PermissionsApiFixture` in the project's `Infrastructure/`)
- `tests/Core.InfrastructureTests.<Lib>`: a library against real infrastructure (Postgres, Garage/S3, Redis, Kafka, Keycloak fixtures)
- Shared fixtures in `tests/Core.IntegrationTests.Shared/Fixtures` (except `KafkaFixture`); shared helpers (`TestLogger`, `TestUnitOfWork`) in `tests/Core.Tests.Shared`

## Working rules

- Small, focused changes; one task per branch, named `feature/core-XX` or `fix/core-XX`; never push to main
- Ask in the issue if a task needs an architecture or contract change
- Update docs when behaviour changes

## Workflow

- On a design change, update the Linear ticket description before touching code
- Check the existing library/package first; no new packages for marginal gain

## C# style

- Primary constructors
- Collection expressions (`[]`, `[.. x]`) for initializers and conversions; `new List<T>()` is fine for an empty `var` local
- UTF-8 literals (`"text"u8`) for byte content
- `sealed` entities with `{ get; set; }` for lib-owned tables; options with `{ get; init; }` (`{ get; set; }` for collections defaulted in `PostConfigure`); records for small value/result types
- Comments: one short line, only for the non-obvious "why"
- Simplest construct that works; no abstraction with a single consumer
- Ambient context (correlation/trace) over parameters threaded through every call

## Library structure

- One project per concern (`Core.Caching`, `Core.Storage`, …)
- New libs keep implementations and provider seams `internal`, with `InternalsVisibleTo` for the test project (as `Core.Storage` does)
- Third-party types (AWS, Redis, Kafka) never leak into public APIs; use own translation types
- One `XxxDependencyInstaller.AddXxx(...)` extension per project; generic `AddXxx<TContext>` when the lib owns tables
- Lib-owned tables: an interface with `DbSet`s implemented by the consumer's DbContext (`IOutbox`, `IFileStore`) + `IEntityTypeConfiguration`
- Folders per kind, namespace follows folder: `Commands/`, `Queries/`, `Models/`, `Controllers/`, `Entities/`, `Configurations/`, `Jobs/`, `Errors/`
- Services don't call `SaveChanges`; the command's unit of work / transaction decorator commits. Jobs have no unit of work and save per chunk
- Libs with commands/queries register their handlers via `AddCqrs(ownAssembly)` inside `AddXxx`; consumers call `AddXxx` before `AddCqrsDecorators` (TryDecorate only wraps handlers already registered)
- Libs with domain event handlers register them via `AddDomainEvents(ownAssembly)` inside `AddXxx`
- Errors: `Result` / `Result<T>` with `ResultCode`; messages as constants in `Errors/ErrorMessages.cs`

## Options

- `const string SectionName`; bind + `.Validate(...)` per rule + `.ValidateOnStart()`
- To compare with another section's value, use `.Validate<IOptions<TOther>>(...)`
- Collections: the configuration binder **appends** configured items to a default array/list, so keep the property empty and apply defaults in `PostConfigure` only when nothing is configured
- Human-friendly units in config (`MaxFileSizeInMb`), converted internally

## Background jobs

Reference: `MarkUploadedFilesJob`, `CleanupStoredFilesJob`.

- `IBackgroundJob` with `[DisallowConcurrentExecution]` and `[Retry(0)]` (the next scheduled run retries); registered with `AddRecurringJob` and a cron from options validated by `CronValidator`
- Load candidates once, process in chunks of `BatchSize`, persist per chunk
- On failure: log what was processed plus the exception, then rethrow; summary info log in `finally`
- Do the external side effect before the DB write when a leftover row is retryable but an orphan would not be (e.g. delete from storage, then the row)

## Tests

- `// Arrange` / `// Act` / `// Assert` comments; no helper methods: query inline, assign to a local, then assert
- Test our own decisions at their boundary, never framework/library behaviour (EF, Hangfire, S3)
- Commands/queries are tested through `IRequestDispatcher` with the production registrations (unit of work + decorators), never by calling `Handle` and saving manually
- Integration tests use Testcontainers: each collection gets its own containers via `ICollectionFixture<XxxFixture>`; fixtures live in `Core.IntegrationTests.Shared` (except `KafkaFixture`)
- `TestLogger<T>` instead of NSubstitute for loggers of internal types (NSubstitute cannot proxy them)
- Naming: `Method_WithCondition_ShouldOutcome`
