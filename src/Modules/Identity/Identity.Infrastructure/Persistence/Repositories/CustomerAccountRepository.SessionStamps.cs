using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public partial class CustomerAccountRepository
{
    /// <inheritdoc />
    public async Task RecordSuccessfulSessionAsync(
        Guid customerAccountId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    )
    {
        if (!recordLoginActivity && !markPasswordExpired)
            return;

        using var _ = BeginPreAuthLookup("CustomerAccountRepository.RecordSuccessfulSession");
        var query = DbSet
            .IgnoreQueryFilters()
            .Where(u => u.Id == customerAccountId && !u.IsDeleted);

        // Set-based UPDATE intentionally leaves RowVersion untouched so parallel customer account sessions do not
        // collide on optimistic concurrency tokens while still maintaining ModifiedAt accuracy.
        if (recordLoginActivity && markPasswordExpired)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.LastLoginAt, utcNow)
                        .SetProperty(u => u.FailedLoginAttempts, 0)
                        .SetProperty(u => u.LockoutEnd, (DateTime?)null)
                        .SetProperty(u => u.MustChangePassword, true)
                        .SetProperty(u => u.ModifiedAt, utcNow),
                ct
            );
        }
        else if (recordLoginActivity)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.LastLoginAt, utcNow)
                        .SetProperty(u => u.FailedLoginAttempts, 0)
                        .SetProperty(u => u.LockoutEnd, (DateTime?)null)
                        .SetProperty(u => u.ModifiedAt, utcNow),
                ct
            );
        }
        else
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.MustChangePassword, true)
                        .SetProperty(u => u.ModifiedAt, utcNow),
                ct
            );
        }
    }
}
