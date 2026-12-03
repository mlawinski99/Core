---
name: new-library
description: Create a new Core.Xxx library project and its test project. Use when a new concern needs its own library.
---

# New library

1. Check first whether an existing library in `src/` or a package already in `Directory.Packages.props` covers the need; no new package for marginal gain.
2. Decide its level (base, infrastructure or feature, see `AGENTS.md`) and reference only same or lower levels. Base libraries get no ASP.NET Core, EF or Hangfire packages.
3. Create `src/Core.Xxx/Core.Xxx.csproj` (`Microsoft.NET.Sdk`; target framework comes from `Directory.Build.props`). `PackageReference` without `Version`; add new versions only to `Directory.Packages.props`.
4. Keep implementations and provider seams `internal`; let the test project see them (as `src/Core.Storage/Core.Storage.csproj`):
   ```xml
   <ItemGroup>
       <InternalsVisibleTo Include="Core.UnitTests.Xxx" />
   </ItemGroup>
   ```
5. One public `XxxDependencyInstaller.AddXxx(...)` (generic `AddXxx<TContext>` if it owns tables, see the `lib-owned-table` skill); `AddCqrs(ownAssembly)` / `AddDomainEvents(ownAssembly)` inside it when it has handlers.
6. Options: `const string SectionName`, bind, `.Validate(...)` per rule, `.ValidateOnStart()` (see `src/Core.Storage/StorageDependencyInstaller.cs`). Human-friendly units in config.
7. Third-party types never appear in the public API.
8. Test project `tests/Core.UnitTests.Xxx` or `tests/Core.InfrastructureTests.Xxx` (copy a sibling csproj, e.g. `tests/Core.InfrastructureTests.Storage`).
9. Add both to `Core.slnx`:
   ```sh
   dotnet sln Core.slnx add src/Core.Xxx/Core.Xxx.csproj
   dotnet sln Core.slnx add tests/Core.UnitTests.Xxx/Core.UnitTests.Xxx.csproj
   ```
10. Restore, build, format check and test:
    ```sh
    dotnet restore Core.slnx && dotnet build Core.slnx -c Release --no-restore
    dotnet format Core.slnx --verify-no-changes --no-restore
    dotnet test tests/Core.UnitTests.Xxx -c Release --no-build
    ```
11. Add the library to the levels list in `AGENTS.md`.
