---
name: review-checklist
description: Checklist for reviewing a Core pull request or branch diff. Use when reviewing changes before merge.
---

# Review checklist

Get the diff: `git diff origin/main...HEAD` (or `gh pr diff <n>`).

- [ ] **Bugs and security**: logic errors, null handling, missing cancellation tokens, injection, secrets or credentials committed, sensitive data in logs.
- [ ] **Tests**: no acceptance test deleted, skipped or loosened (look for removed `[Fact]`, `Skip =`, weaker assertions); every bug fix has a regression test; AAA comments and `Method_WithCondition_ShouldOutcome` naming.
- [ ] **Dependency direction**: new `ProjectReference`s go base -> infrastructure -> feature only (levels in `AGENTS.md`); base libraries get no ASP.NET Core, EF or Hangfire packages; no cycles.
- [ ] **No third-party types in public APIs**: AWS, Redis, Kafka types stay internal behind own translation types.
- [ ] **Unit of work**: services don't call `SaveChanges`; only jobs save, per chunk.
- [ ] **Options**: `SectionName`, `.Validate(...)` per rule and `.ValidateOnStart()`; collection defaults in `PostConfigure`.
- [ ] **CQRS registration**: handlers registered via `AddCqrs(ownAssembly)` inside `AddXxx`; consumers and test fixtures call `AddXxx` before `AddCqrsDecorators`.
- [ ] **Packages**: versions only in `Directory.Packages.props` (no `Version=` in a csproj); no new package for marginal gain.
- [ ] **Style**: rules in `AGENTS.md` (primary constructors, collection expressions, `sealed` entities, `internal` implementations in new libs).
- [ ] **Docs** updated when behaviour changes.
- [ ] **CI green**: `gh pr checks <n>`, or locally:
  ```sh
  dotnet format Core.slnx --verify-no-changes --no-restore
  dotnet build Core.slnx -c Release --no-restore
  dotnet test Core.slnx -c Release --no-build
  ```
