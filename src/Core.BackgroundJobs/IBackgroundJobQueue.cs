using Core.CQRS;
using Core.ResultPattern;

namespace Core.BackgroundJobs;

// commands are stored as plain JSON: declare collections as List<T> or T[]
public interface IBackgroundJobQueue
{
    string Enqueue<TResult>(ICommand<TResult> command) where TResult : IResultState;
    string Schedule<TResult>(ICommand<TResult> command, TimeSpan delay) where TResult : IResultState;
}
