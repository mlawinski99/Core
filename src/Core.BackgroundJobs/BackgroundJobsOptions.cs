namespace Core.BackgroundJobs;

internal class BackgroundJobsOptions
{
    public const string SectionName = "BackgroundJobs";

    public int RetryAttempts { get; init; } = 3;
}
