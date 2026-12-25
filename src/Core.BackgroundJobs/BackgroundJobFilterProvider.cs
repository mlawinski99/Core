using System.Reflection;
using Core.BackgroundJobs.Attributes;
using Core.BackgroundJobs.Jobs;
using Hangfire;
using Hangfire.Common;

namespace Core.BackgroundJobs;

// translates Core attributes into Hangfire filters, so jobs never reference Hangfire
internal class BackgroundJobFilterProvider(int defaultRetryAttempts) : IJobFilterProvider
{
    public IEnumerable<JobFilter> GetFilters(Job job)
    {
        var isCommandJob = job.Type == typeof(ExecuteCommandJob);

        // all command jobs share one job type, so their attributes come from the command
        var source = isCommandJob ? job.Args.FirstOrDefault()?.GetType() : job.Type;

        var concurrency = source?.GetCustomAttribute<DisallowConcurrentExecutionAttribute>(inherit: true);

        if (concurrency is not null)
        {
            var filter = isCommandJob
                ? new DisableConcurrentExecutionAttribute(GetCommandLock(job.Args[0], concurrency.Key), concurrency.TimeoutSeconds)
                : new DisableConcurrentExecutionAttribute(concurrency.TimeoutSeconds);

            yield return new JobFilter(filter, JobFilterScope.Type, order: null);
        }

        var retry = source?.GetCustomAttribute<RetryAttribute>(inherit: true);

        yield return new JobFilter(
            new AutomaticRetryAttribute
            {
                Attempts = retry?.Attempts ?? defaultRetryAttempts,
                OnAttemptsExceeded = AttemptsExceededAction.Fail
            },
            JobFilterScope.Type,
            order: null);
    }

    // one lock per command type, or per key value when the command declares a key
    private static string GetCommandLock(object command, string? key)
    {
        var type = command.GetType();
        var name = $"command-lock:{type.FullName}";

        if (key is null)
            return name;

        var property = type.GetProperty(key)
            ?? throw new InvalidOperationException($"{type.Name} has no public property '{key}' to use as its concurrency key");

        // Hangfire formats the lock name with string.Format, so the key value must not contain braces
        return $"{name}:{property.GetValue(command)}";
    }
}
