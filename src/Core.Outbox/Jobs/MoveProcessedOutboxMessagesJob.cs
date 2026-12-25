using Core.BackgroundJobs;
using Core.BackgroundJobs.Attributes;
using Core.DateTimeProvider;
using Core.Logger;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Core.Outbox.Jobs;

[DisallowConcurrentExecution]
// no retries, the next scheduled run picks up whatever failed
[Retry(0)]
internal class MoveProcessedOutboxMessagesJob<TContext>(
    TContext db,
    IAppLogger<MoveProcessedOutboxMessagesJob<TContext>> logger,
    IDateTimeProvider dateTimeProvider,
    IOptions<OutboxOptions> options)
    : IBackgroundJob
    where TContext : DbContext, IOutbox
{
    public const string JobId = "move-processed-outbox-messages";

    private readonly OutboxOptions _options = options.Value;

    public async Task Run(CancellationToken cancellationToken)
    {
        var processedBeforeUtc = dateTimeProvider.UtcNow.AddDays(-_options.MoveAfterDays);
        var movedTotal = 0;

        while (true)
        {
            var messages = await db.OutboxMessages
                .Where(m => m.ProcessedOn != null && m.ProcessedOn < processedBeforeUtc)
                .OrderBy(m => m.ProcessedOn)
                .Take(_options.MoveBatchSize)
                .ToListAsync(cancellationToken);

            if (messages.Count == 0)
                break;

            db.ProcessedOutboxMessages.AddRange(messages.Select(OutboxMapper.ToProcessed));
            db.OutboxMessages.RemoveRange(messages);

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();

            movedTotal += messages.Count;
        }

        logger.LogInformation("Moved {MovedCount} outbox messages processed before {ProcessedBeforeUtc} to ProcessedOutboxMessages", movedTotal, processedBeforeUtc);
    }
}
