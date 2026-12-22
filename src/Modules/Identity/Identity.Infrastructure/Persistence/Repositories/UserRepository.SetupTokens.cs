using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Atomic setup-token attempt throttling, consumption, and safe scalar credential updates
/// for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <inheritdoc />
    public async Task<bool> TryIncrementSetupTokenFailedAttemptsAsync(
        Guid adminId,
        int maxAttempts = 5,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("AdminRepository.TryIncrementSetupTokenFailedAttempts");
        var now = DateTime.UtcNow;
        if (IsInMemoryProvider())
        {
            var admin = await Context
                .Set<global::Identity.Domain.Entities.User>()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == adminId
                        && !a.IsDeleted
                        && !a.IsAccountActivated
                        && a.AccountSetupTokenHash != null
                        && a.AccountSetupTokenFailedAttempts < maxAttempts,
                    ct
                );
            if (admin is null)
                return false;

            admin.AccountSetupTokenFailedAttempts += 1;
            admin.ModifiedAt = now;
            await Context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await Context
            .Set<global::Identity.Domain.Entities.User>()
            .IgnoreQueryFilters()
            .Where(a =>
                a.Id == adminId
                && !a.IsDeleted
                && !a.IsAccountActivated
                && a.AccountSetupTokenHash != null
                && a.AccountSetupTokenFailedAttempts < maxAttempts
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(
                            a => a.AccountSetupTokenFailedAttempts,
                            a => a.AccountSetupTokenFailedAttempts + 1
                        )
                        .SetProperty(a => a.ModifiedAt, now),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task<bool> TryConsumeSetupTokenAsync(
        Guid adminId,
        string expectedTokenHash,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("AdminRepository.TryConsumeSetupToken");
        if (IsInMemoryProvider())
        {
            var admin = await Context
                .Set<global::Identity.Domain.Entities.User>()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == adminId
                        && !a.IsDeleted
                        && !a.IsAccountActivated
                        && a.AccountSetupTokenHash == expectedTokenHash
                        && a.AccountSetupTokenExpiry != null
                        && a.AccountSetupTokenExpiry > utcNow
                        && a.AccountSetupTokenFailedAttempts < 5,
                    ct
                );
            if (admin is null)
                return false;

            admin.AccountSetupTokenHash = null;
            admin.AccountSetupTokenExpiry = null;
            admin.AccountSetupTokenFailedAttempts = 0;
            admin.ModifiedAt = utcNow;
            await Context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await Context
            .Set<global::Identity.Domain.Entities.User>()
            .IgnoreQueryFilters()
            .Where(a =>
                a.Id == adminId
                && !a.IsDeleted
                && !a.IsAccountActivated
                && a.AccountSetupTokenHash == expectedTokenHash
                && a.AccountSetupTokenExpiry != null
                && a.AccountSetupTokenExpiry > utcNow
                && a.AccountSetupTokenFailedAttempts < 5
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.AccountSetupTokenHash, (string?)null)
                        .SetProperty(a => a.AccountSetupTokenExpiry, (DateTime?)null)
                        .SetProperty(a => a.AccountSetupTokenFailedAttempts, 0)
                        .SetProperty(a => a.ModifiedAt, utcNow),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public void MarkPasswordCredentialsUpdated(global::Identity.Domain.Entities.User admin)
    {
        var trackedLocal = Context.Set<global::Identity.Domain.Entities.User>().Local.FirstOrDefault(a => a.Id == admin.Id);
        if (trackedLocal is not null && !ReferenceEquals(trackedLocal, admin))
        {
            trackedLocal.PasswordHash = admin.PasswordHash;
            trackedLocal.PasswordLastChanged = admin.PasswordLastChanged;
            trackedLocal.MustChangePassword = admin.MustChangePassword;
            trackedLocal.FailedLoginAttempts = admin.FailedLoginAttempts;
            trackedLocal.LockoutEnd = admin.LockoutEnd;
            return;
        }

        var entry = Context.Entry(admin);
        if (entry.State == EntityState.Detached)
        {
            admin.Tenant = null;
            admin.AdminRoles = [];
            Context.Attach(admin);
            entry = Context.Entry(admin);
            entry.Property(a => a.PasswordHash).IsModified = true;
            entry.Property(a => a.PasswordLastChanged).IsModified = true;
            entry.Property(a => a.MustChangePassword).IsModified = true;
            entry.Property(a => a.FailedLoginAttempts).IsModified = true;
            entry.Property(a => a.LockoutEnd).IsModified = true;
        }
    }

    private bool IsInMemoryProvider() =>
        string.Equals(
            Context.Database.ProviderName,
            "Microsoft.EntityFrameworkCore.InMemory",
            StringComparison.Ordinal
        );
}
