---
name: acceptance-tests
description: Turn a Linear issue's acceptance criteria into failing tests before implementation. Use when starting an issue as the tester, or when an issue lists acceptance criteria.
---

# Acceptance tests

1. Read the issue and list each acceptance criterion; write one test per criterion (`Method_WithCondition_ShouldOutcome`).
2. Pick the project:
   - `tests/Core.IntegrationTests.<Lib>`: API end to end against real Postgres with fake auth and users. Uses the project's own fixture in `Infrastructure/` (`UsersApiFixture`, `PermissionsApiFixture`) and an HTTP client.
   - `tests/Core.InfrastructureTests.<Lib>`: a library against real infrastructure (Postgres, Garage/S3, Redis, Kafka, Keycloak). Commands/queries go through `IRequestDispatcher` with production registrations.
3. Use the existing fixtures: `tests/Core.IntegrationTests.Shared/Fixtures` (`PostgresFixture`, `GarageFixture`, `RedisFixture`, `KeycloakFixture`); `KafkaFixture` lives in `tests/Core.InfrastructureTests.Kafka/Fixtures`. Each collection gets its own containers:
   ```csharp
   [CollectionDefinition("Storage")]
   public class StorageTestCollection : ICollectionFixture<GarageFixture>, ICollectionFixture<PostgresFixture>;
   ```
   and the test class has `[Collection("Storage")]` (see `tests/Core.InfrastructureTests.Storage/Collections/`).
4. `// Arrange` / `// Act` / `// Assert`; no helper methods; query inline into a local, then assert.
5. Run them (Docker must be running) and confirm each fails for the right reason: a missing behaviour or a wrong result, not a compile error, container failure or bad setup. Stubs that compile but are not implemented are fine.
   ```sh
   dotnet build Core.slnx -c Release --no-restore
   dotnet test tests/<Project> -c Release --no-build --filter "FullyQualifiedName~<Class>"
   ```
6. Hand over with the list of tests and the observed failures.

Never delete, skip or loosen an acceptance test later; if one is wrong, raise it in the issue.
