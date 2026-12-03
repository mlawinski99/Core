---
name: background-job
description: Add a recurring background job to a Core library (Hangfire via Core.BackgroundJobs). Use when work must run on a schedule, e.g. cleanup, sync or retry processing.
---

# Background job

References: `src/Core.Storage/MarkUploadedFilesJob.cs`, `src/Core.Storage/CleanupStoredFilesJob.cs` (also `src/Core.Outbox/Jobs/`).

1. Class in `Jobs/` (or next to its peers), `internal`, primary constructor, implementing `IBackgroundJob`:
   ```csharp
   [DisallowConcurrentExecution]
   [Retry(0)] // the next scheduled run retries
   internal class CleanupStoredFilesJob<TContext>(TContext db, IStorageService storageService,
       IAppLogger<CleanupStoredFilesJob<TContext>> logger, IDateTimeProvider dateTimeProvider,
       IOptions<StoredFileOptions> options) : IBackgroundJob where TContext : DbContext, IFileStore
   {
       public const string JobId = "cleanup-stored-files";
   ```
2. Options: cron and `BatchSize` properties, validated with `CronValidator.IsValid(...)` and a range check, plus `.ValidateOnStart()`.
3. Register in `AddXxx`:
   ```csharp
   services.AddRecurringJob<CleanupStoredFilesJob<TContext>>(
       CleanupStoredFilesJob<TContext>.JobId, sp => sp.GetRequiredService<IOptions<StoredFileOptions>>().Value.CleanupCron);
   ```
4. `Run`: load candidate ids once, then `foreach (var batch in ids.Chunk(_options.BatchSize))` and persist after each chunk (`SaveChangesAsync` + `ChangeTracker.Clear()`, or `ExecuteDeleteAsync`). Jobs have no unit of work.
5. Do the external side effect before the DB write when a leftover row is retryable but an orphan would not be (delete from storage, then the row).
6. Track processed ids; `catch`: log the processed ids plus the exception, then `throw`; `finally`: one summary info log.
7. Tests in `tests/Core.InfrastructureTests.<Lib>`: construct the job directly with `TestLogger<T>` (see `tests/Core.InfrastructureTests.Storage/MarkUploadedFilesJobTests.cs`); cover chunking (small `BatchSize`), a failure mid-run, and the side-effect order.
