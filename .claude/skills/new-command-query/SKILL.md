---
name: new-command-query
description: Add a command or query (handler, validator, errors, optional controller endpoint) to a Core library. Use when a library needs new business logic or a new API operation.
---

# New command or query

Reference: `src/Core.Outbox` (`Commands/DiscardDeadLetter.cs`, `Queries/GetDeadLetters.cs`, `Controllers/OutboxController.cs`).

1. Write the failing test first (see the `tdd` skill), through `IRequestDispatcher`.
2. Handler in `Commands/` or `Queries/` (namespace follows folder), `internal sealed`, primary constructor:
   ```csharp
   public record DiscardDeadLetterCommand(Guid Id) : ICommand<Result>;

   internal sealed class DiscardDeadLetter(IOutbox outbox, IDateTimeProvider dateTimeProvider)
       : ICommandHandler<DiscardDeadLetterCommand, Result>
   ```
   Use `INonTransactionalCommand<T>` only when the command must not run in a transaction (e.g. external calls only).
3. Don't call `SaveChanges`; the transaction decorator commits.
4. Return `Result` / `Result<T>` (`Result.Success`, `Result.NotFound(...)`, `Result.BadRequest(...)`; codes in `src/Core.ResultPattern/ResultCode.cs`). Messages are constants in `Errors/ErrorMessages.cs`, used via `using static`.
5. Validator: a FluentValidation `AbstractValidator<TCommand>` (see `src/Core.Identity/Users/Validators/LogoutUserCommandValidator.cs`) with messages as constants.
6. Registration: `AddXxx` calls `services.AddCqrs(typeof(XxxDependencyInstaller).Assembly)` (see `src/Core.Outbox/OutboxDependencyInstaller.cs`). Consumers call `AddXxx` before `AddCqrsDecorators`.
7. Optional endpoint in `Controllers/` on `BaseController` (`src/Core.Web/BaseController.cs`), dispatching only:
   ```csharp
   [HttpPost("dead-letters/{id:guid}/discard")]
   public async Task<Result> DiscardDeadLetter(Guid id) =>
       await _requestDispatcher.Dispatch(new DiscardDeadLetterCommand(id));
   ```
   See also `src/Core.Identity/Controllers/UsersController.cs`.
8. Tests via `IRequestDispatcher` with production registrations (example: `tests/Core.InfrastructureTests.Outbox/DeadLetterHandlerTests.cs`); API tests in `tests/Core.IntegrationTests.<Lib>`.
9. Run `dotnet format Core.slnx --verify-no-changes --no-restore` and the project's tests.
