using Core.BackgroundJobs.Jobs;
using Core.CQRS;
using Core.ResultPattern;
using Hangfire;

namespace Core.BackgroundJobs;

// the token passed to Run is a placeholder: Hangfire replaces it with the job's own token when the job runs
internal sealed class BackgroundJobQueue(IBackgroundJobClient client) : IBackgroundJobQueue
{
    public string Enqueue<TResult>(ICommand<TResult> command) where TResult : IResultState =>
        client.Enqueue<ExecuteCommandJob>(job => job.Run(command, CancellationToken.None));

    public string Schedule<TResult>(ICommand<TResult> command, TimeSpan delay) where TResult : IResultState =>
        client.Schedule<ExecuteCommandJob>(job => job.Run(command, CancellationToken.None), delay);
}
