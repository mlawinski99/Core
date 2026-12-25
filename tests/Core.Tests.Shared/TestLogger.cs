using Core.Logger;
using Microsoft.Extensions.Logging;

namespace Core.Tests.Shared;

public record LogEntry(LogLevel Level, string Message, object[] Args, Exception? Exception = null);

public class TestLogger<T> : IAppLogger<T>
{
    public List<LogEntry> Entries { get; } = [];

    public void LogInformation(string message, params object[] args) => Entries.Add(new(LogLevel.Information, message, args));
    public void LogWarning(string message, params object[] args) => Entries.Add(new(LogLevel.Warning, message, args));
    public void LogDebug(string message, params object[] args) => Entries.Add(new(LogLevel.Debug, message, args));
    public void LogError(string message, params object[] args) => Entries.Add(new(LogLevel.Error, message, args));
    public void LogError(Exception exception, string message, params object[] args) =>
        Entries.Add(new(LogLevel.Error, message, args, exception));
}
