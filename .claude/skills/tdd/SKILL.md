---
name: tdd
description: Red/green/refactor loop for any code change or bug fix in Core. Use before writing production code, and when fixing a bug (regression test first).
---

# TDD

1. **Red**: write one failing test.
   - Pure logic: `tests/Core.UnitTests.<Lib>` (no containers).
   - Commands/queries: through `IRequestDispatcher` with the production registrations (`AddXxx` + `AddCqrsDecorators`), never by calling `Handle` and saving manually. These need Postgres, so they go in `tests/Core.InfrastructureTests.<Lib>` (see `tests/Core.InfrastructureTests.Outbox/DeadLetterHandlerTests.cs`).
   - Name it `Method_WithCondition_ShouldOutcome`.
   - `// Arrange` / `// Act` / `// Assert` comments; no helper methods: query inline, assign to a local, then assert.
   - Loggers of internal types: `TestLogger<T>` from `tests/Core.Tests.Shared`, not NSubstitute.
2. Run only that test and confirm it fails for the expected reason (not a compile error or setup failure):
   ```sh
   dotnet build Core.slnx -c Release --no-restore
   dotnet test tests/<Project> -c Release --no-build --filter "FullyQualifiedName~Class.Method"
   ```
3. **Green**: write the simplest production code that passes; rerun the same command.
4. **Refactor**: clean up with the test green; follow `AGENTS.md` style rules.
5. Before finishing, run the format check and the tests of the affected projects:
   ```sh
   dotnet format Core.slnx --verify-no-changes --no-restore
   dotnet test tests/<Project> -c Release --no-build
   ```

Bug fixes: the regression test must reproduce the bug (red) before the fix.
Test our own decisions at their boundary, never EF, Hangfire or S3 behaviour.
