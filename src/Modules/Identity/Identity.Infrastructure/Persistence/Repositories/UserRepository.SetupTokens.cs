using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Atomic setup-token attempt throttling, consumption, and safe scalar credential updates
/// for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <inheritdoc />
    public async Task<bool> TryIncrementSetupTokenFailedAttemptsAsync(
        Guid userId,
        int maxAttempts = 5,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.TryIncrementSetupTokenFailedAttempts");
        var now = DateTime.UtcNow;
        if (IsInMemoryProvider())
        {
            var user = await Context
                .Set<global::Identity.Domain.Entities.User>()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == userId
                        && !a.IsDeleted
                        && !a.IsAccountActivated
                        && a.AccountSetupTokenHash != null
                        && a.AccountSetupTokenFailedAttempts < maxAttempts,
                    ct
                );
            if (user is null)
                return false;

            user.AccountSetupTokenFailedAttempts += 1;
            user.ModifiedAt = now;
            await Context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await Context
            .Set<global::Identity.Domain.Entities.User>()
            .IgnoreQueryFilters()
            .Where(a =>
                a.Id == userId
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
        Guid userId,
        string expectedTokenHash,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.TryConsumeSetupToken");
        if (IsInMemoryProvider())
        {
            var user = await Context
                .Set<global::Identity.Domain.Entities.User>()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == userId
                        && !a.IsDeleted
                        && !a.IsAccountActivated
                        && a.AccountSetupTokenHash == expectedTokenHash
                        && a.AccountSetupTokenExpiry != null
                        && a.AccountSetupTokenExpiry > utcNow
                        && a.AccountSetupTokenFailedAttempts < 5,
                    ct
                );
            if (user is null)
                return false;

            user.AccountSetupTokenHash = null;
            user.AccountSetupTokenExpiry = null;
            user.AccountSetupTokenFailedAttempts = 0;
            user.ModifiedAt = utcNow;
            await Context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await Context
            .Set<global::Identity.Domain.Entities.User>()
            .IgnoreQueryFilters()
            .Where(a =>
                a.Id == userId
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
    public void MarkPasswordCredentialsUpdated(global::Identity.Domain.Entities.User user)
    {
        var trackedLocal = Context.Set<global::Identity.Domain.Entities.User>().Local.FirstOrDefault(a => a.Id == user.Id);
        if (trackedLocal is not null && !ReferenceEquals(trackedLocal, user))
        {
            trackedLocal.PasswordHash = user.PasswordHash;
            trackedLocal.PasswordLastChanged = user.PasswordLastChanged;
            trackedLocal.MustChangePassword = user.MustChangePassword;
            trackedLocal.FailedLoginAttempts = user.FailedLoginAttempts;
            trackedLocal.LockoutEnd = user.LockoutEnd;
            return;
        }

        var entry = Context.Entry(user);
        if (entry.State == EntityState.Detached)
        {
            user.Tenant = null;
            user.UserRoles = [];
            Context.Attach(user);
            entry = Context.Entry(user);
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
