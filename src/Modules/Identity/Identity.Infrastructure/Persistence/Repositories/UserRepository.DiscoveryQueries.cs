using System.Runtime.CompilerServices;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Cross-tenant login discovery, token lookup, and filtered streaming queries for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Retrieves a tracked operator across all tenants matching the specified account setup token hash.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetBySetupTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetBySetupTokenHash");
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.AccountSetupTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked operator across all tenants matching the specified magic-link token hash.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByMagicLinkTokenHash");
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.MagicLinkTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves all non-expired operator accounts matching a magic-link token hash across workspaces.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetAllByMagicLinkTokenHash");
        var now = DateTime.UtcNow;
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a =>
                !a.IsDeleted
                && a.MagicLinkTokenHash == tokenHash
                && a.MagicLinkTokenExpiry != null
                && a.MagicLinkTokenExpiry > now
            )
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Discovers all non-deleted operator workspaces associated with an email address without tracking.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.FindByEmailAcrossTenants");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a => !a.IsDeleted && a.Email.ToLower() == normalized)
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .AsNoTracking()
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked, recovery-eligible operator by normalized email across active workspaces.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByEmailForPasswordReset");
        var normalized = email.Trim().ToLowerInvariant();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a =>
                !a.IsDeleted
                && a.IsActive
                && a.IsAccountActivated
                && a.Email.ToLower() == normalized
                && (
                    a.Tenant == null
                    || (a.Tenant.IsActive && !a.Tenant.IsSuspended && !a.Tenant.IsDeleted)
                )
            );

        if (tenantId.HasValue)
        {
            return await query.FirstOrDefaultAsync(a => a.TenantId == tenantId.Value, ct);
        }

        return await query.OrderBy(a => a.TenantId == null ? 0 : 1).FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves all tracked, recovery-eligible operator records matching a normalized email across active workspaces.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByEmailForPasswordResetAsync(
        string email,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetAllByEmailForPasswordReset");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a =>
                !a.IsDeleted
                && a.IsActive
                && a.IsAccountActivated
                && a.Email.ToLower() == normalized
                && (
                    a.Tenant == null
                    || (a.Tenant.IsActive && !a.Tenant.IsSuspended && !a.Tenant.IsDeleted)
                )
            )
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Directly updates the magic-link token hash and expiration across the specified operator IDs.
    /// </summary>
    public async Task UpdateMagicLinkTokenAsync(
        IReadOnlyList<Guid> userIds,
        string tokenHash,
        DateTime expiry,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.UpdateMagicLinkToken");
        await AsQueryable()
            .IgnoreQueryFilters()
            .Where(a => userIds.Contains(a.Id))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.MagicLinkTokenHash, tokenHash)
                        .SetProperty(a => a.MagicLinkTokenExpiry, expiry),
                ct
            );
    }

    /// <summary>
    /// Loads untracked, non-deleted users by id (ambient tenant filters bypassed) together with their tenant and
    /// tenant settings, for the SSO workspace picker. Order: platform user first, then by tenant name.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetByIdsWithTenantAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByIdsWithTenant");
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a => !a.IsDeleted && ids.Contains(a.Id))
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked, non-deleted operator with its tenant by ID, bypassing ambient tenant query filters.
    /// Used by passwordless second-factor completion where the account comes from a server-side ticket.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetByIdTrackedWithTenantAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByIdTrackedWithTenant");
        return await AsQueryableIgnoreFilters()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, ct);
    }

    /// <summary>
    /// Atomically redeems a magic-link token: a single set-based UPDATE clears the hash/expiry on every
    /// user row still holding an unexpired copy of the token. The affected-row count tells the caller whether
    /// it won the race (0 = replay, concurrent consumption or expiry).
    /// </summary>
    public async Task<int> TryConsumeMagicLinkTokenAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.TryConsumeMagicLinkToken");
        var now = DateTime.UtcNow;
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(a =>
                !a.IsDeleted
                && a.MagicLinkTokenHash == tokenHash
                && a.MagicLinkTokenExpiry != null
                && a.MagicLinkTokenExpiry > now
            )
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.MagicLinkTokenHash, (string?)null)
                        .SetProperty(a => a.MagicLinkTokenExpiry, (DateTime?)null),
                ct
            );
    }

    /// <summary>
    /// Retrieves all tracked operator records matching an email with tenant settings for workspace login discovery.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByEmailForLoginDiscoveryAsync(
        string email,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetAllByEmailForLoginDiscovery");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a => !a.IsDeleted && a.Email.ToLower() == normalized)
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Finds all active, non-deleted operator workspaces matching an email, username, or phone number.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> FindByIdentifierAcrossTenantsAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.FindByIdentifierAcrossTenants");
        var normalized = identifier.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a =>
                !a.IsDeleted
                && a.IsActive
                && (
                    a.Email.ToLower() == normalized
                    || a.Username.ToLower() == normalized
                    || (a.PhoneNumber != null && a.PhoneNumber == identifier.Trim())
                )
            )
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .AsNoTracking()
            .ToListAsync(ct);
    }
}
