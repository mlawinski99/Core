using Core.ResultPattern;

namespace Core.BackgroundJobs.Errors;

// thrown for a failed Result so Hangfire retries the command job
internal sealed class CommandJobFailedException(string commandName, ResultCode code, string? error)
    : Exception($"{commandName} failed with {code}: {error}");
