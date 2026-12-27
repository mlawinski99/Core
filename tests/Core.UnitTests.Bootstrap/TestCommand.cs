using Core.CQRS;
using Core.ResultPattern;
using FluentValidation;

namespace Core.UnitTests.Bootstrap;

public record TestCommand(string Name) : ICommand<Result>;

internal sealed class TestCommandHandler : ICommandHandler<TestCommand, Result>
{
    public Task<Result> Handle(TestCommand command, CancellationToken cancellationToken) => Task.FromResult(Result.Success);
}

internal sealed class TestCommandValidator : AbstractValidator<TestCommand>
{
    public const string NameRequired = "Name is required";

    public TestCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage(NameRequired);
    }
}
