using Core.DateTimeProvider;
using Core.DomainTypes;
using Core.RequestContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.DataAccessTypes;

internal class AuditableInterceptor(IDateTimeProvider dateTimeProvider, IUserProvider userProvider)
    : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyAuditInfo(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditInfo(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAuditInfo(DbContext? context)
    {
        if (context == null) return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
            {
                if (entry.Entity is IAuditableWithUser auditableWithUser)
                {
                    if (entry.State == EntityState.Added)
                    {
                        auditableWithUser.CreatedBy = userProvider.UserId;
                        auditableWithUser.DateCreatedUtc = dateTimeProvider.UtcNow;
                    }

                    auditableWithUser.ModifiedBy = userProvider.UserId;
                    auditableWithUser.DateModifiedUtc = dateTimeProvider.UtcNow;
                }
                else if (entry.Entity is IAuditable auditable)
                {
                    if (entry.State == EntityState.Added)
                        auditable.DateCreatedUtc = dateTimeProvider.UtcNow;
                    auditable.DateModifiedUtc = dateTimeProvider.UtcNow;
                }
            }
        }
    }
}
