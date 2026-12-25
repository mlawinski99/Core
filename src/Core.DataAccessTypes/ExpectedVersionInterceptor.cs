using Core.DomainTypes;
using Core.Logger;
using Core.RequestContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.DataAccessTypes;

internal sealed class ExpectedVersionInterceptor(
    IExpectedVersionProvider expectedVersionProvider,
    IAppLogger<ExpectedVersionInterceptor> logger) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        EnsureExpectedVersionIsCurrent(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        EnsureExpectedVersionIsCurrent(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    // the version the client edited must still be the newest one stored
    private void EnsureExpectedVersionIsCurrent(DbContext? context)
    {
        var expectedVersion = expectedVersionProvider.ExpectedVersion;

        if (context is null || expectedVersion is null)
            return;

        var entries = context.ChangeTracker
            .Entries()
            .Where(e => e.State == EntityState.Modified && e.Entity is IVersionable)
            .ToList();

        if (entries.Count == 0)
            return;

        if (entries.Count > 1)
        {
            logger.LogWarning(
                "Expected version ignored, {Count} versionable entities were modified in one save", entries.Count);
            return;
        }

        var currentVersion = (int)entries[0].Property(nameof(IVersionable.VersionId)).OriginalValue!;

        if (expectedVersion != currentVersion)
        {
            throw new DbUpdateConcurrencyException(
                $"Expected version {expectedVersion} but current version is {currentVersion}");
        }
    }
}
