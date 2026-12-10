using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public partial class AdminRepository
{
    /// <inheritdoc />
    public async Task RecordSuccessfulSessionAsync(
        Guid adminId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    )
    {
        if (!recordLoginActivity && !markPasswordExpired)
            return;

        using var _ = BeginPreAuthLookup("AdminRepository.RecordSuccessfulSession");
        var query = DbSet.IgnoreQueryFilters().Where(a => a.Id == adminId && !a.IsDeleted);

        // Set-based UPDATE intentionally leaves RowVersion untouched (matching UpdateLastLoginAtAsync)
        // so parallel logins never collide on optimistic concurrency tokens while still stamping ModifiedAt.
        if (recordLoginActivity && markPasswordExpired)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.LastLoginAt, utcNow)
                        .SetProperty(a => a.FailedLoginAttempts, 0)
                        .SetProperty(a => a.LockoutEnd, (DateTime?)null)
                        .SetProperty(a => a.MustChangePassword, true)
                        .SetProperty(a => a.ModifiedAt, utcNow),
                ct
            );
        }
        else if (recordLoginActivity)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.LastLoginAt, utcNow)
                        .SetProperty(a => a.FailedLoginAttempts, 0)
                        .SetProperty(a => a.LockoutEnd, (DateTime?)null)
                        .SetProperty(a => a.ModifiedAt, utcNow),
                ct
            );
        }
        else
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.MustChangePassword, true)
                        .SetProperty(a => a.ModifiedAt, utcNow),
                ct
            );
        }
    }
}
