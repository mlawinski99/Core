using Core.BackgroundJobs.Errors;
using Core.CQRS;
using Core.ResultPattern;

namespace Core.BackgroundJobs.Jobs;

internal sealed class ExecuteCommandJob(IRequestDispatcher dispatcher)
{
    public async Task Run<TResult>(ICommand<TResult> command, CancellationToken cancellationToken) where TResult : IResultState
    {
        var result = await dispatcher.Dispatch(command, cancellationToken);

        if (!result.IsSuccess)
            throw new CommandJobFailedException(command.GetType().Name, result.Code, result.Error);
    }
}
