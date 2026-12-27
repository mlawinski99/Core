using Core.CQRS;
using Core.ResultPattern;
using FluentValidation;

namespace Core.IntegrationTests.Shared.Infrastructure;

public record OtherAssemblyCommand(string Name) : ICommand<Result>;

internal sealed class OtherAssemblyCommandHandler : ICommandHandler<OtherAssemblyCommand, Result>
{
    public Task<Result> Handle(OtherAssemblyCommand command, CancellationToken cancellationToken) => Task.FromResult(Result.Success);
}

public sealed class OtherAssemblyCommandValidator : AbstractValidator<OtherAssemblyCommand>
{
    public const string NameRequired = "Name is required";

    public OtherAssemblyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage(NameRequired);
    }
}
