using System.Runtime.CompilerServices;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Cross-tenant login discovery, token lookup, and filtered streaming queries for <see cref="AdminRepository"/>.
/// </summary>
public partial class AdminRepository
{
    /// <summary>
    /// Retrieves a tracked administrator across all tenants matching the specified account setup token hash.
    /// </summary>
    public async Task<Admin?> GetBySetupTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.AccountSetupTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked administrator across all tenants matching the specified magic-link token hash.
    /// </summary>
    public async Task<Admin?> GetByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.MagicLinkTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves all non-expired administrator accounts matching a magic-link token hash across workspaces.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetAllByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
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
    /// Discovers all non-deleted administrator workspaces associated with an email address without tracking.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    )
    {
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
    /// Retrieves a tracked, recovery-eligible administrator by normalized email across active workspaces.
    /// </summary>
    public async Task<Admin?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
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
    /// Retrieves all tracked, recovery-eligible administrator records matching a normalized email across active workspaces.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetAllByEmailForPasswordResetAsync(
        string email,
        CancellationToken ct = default
    )
    {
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
    /// Directly updates the magic-link token hash and expiration across the specified administrator IDs.
    /// </summary>
    public async Task UpdateMagicLinkTokenAsync(
        IReadOnlyList<Guid> adminIds,
        string tokenHash,
        DateTime expiry,
        CancellationToken ct = default
    )
    {
        await AsQueryable()
            .IgnoreQueryFilters()
            .Where(a => adminIds.Contains(a.Id))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.MagicLinkTokenHash, tokenHash)
                        .SetProperty(a => a.MagicLinkTokenExpiry, expiry),
                ct
            );
    }

    /// <summary>
    /// Loads untracked, non-deleted admins by id (ambient tenant filters bypassed) together with their tenant and
    /// tenant settings, for the SSO workspace picker. Order: platform admin first, then by tenant name.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetByIdsWithTenantAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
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
    /// Retrieves a tracked, non-deleted administrator with its tenant by ID, bypassing ambient tenant query filters.
    /// Used by passwordless second-factor completion where the account comes from a server-side ticket.
    /// </summary>
    public async Task<Admin?> GetByIdTrackedWithTenantAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryableIgnoreFilters()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, ct);
    }

    /// <summary>
    /// Atomically redeems a magic-link token: a single set-based UPDATE clears the hash/expiry on every
    /// admin row still holding an unexpired copy of the token. The affected-row count tells the caller whether
    /// it won the race (0 = replay, concurrent consumption or expiry).
    /// </summary>
    public async Task<int> TryConsumeMagicLinkTokenAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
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
    /// Retrieves all tracked administrator records matching an email with tenant settings for workspace login discovery.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetAllByEmailForLoginDiscoveryAsync(
        string email,
        CancellationToken ct = default
    )
    {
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
    /// Finds all active, non-deleted administrator workspaces matching an email, username, or phone number.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> FindByIdentifierAcrossTenantsAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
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

    /// <inheritdoc />
    public async IAsyncEnumerable<Admin> StreamFilteredAsync(
        Guid? tenantId,
        bool? isActive,
        bool? isSuperAdmin,
        string? search,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var query = AsNoTracking()
            .Where(a => !a.IsDeleted)
            .Where(a => tenantId == null || a.TenantId == tenantId)
            .Where(a => isActive == null || a.IsActive == isActive)
            .Where(a => isSuperAdmin == null || a.IsSuperAdmin == isSuperAdmin);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                (a.Username != null && a.Username.ToLower().Contains(s))
                || (a.FirstName != null && a.FirstName.ToLower().Contains(s))
                || (a.LastName != null && a.LastName.ToLower().Contains(s))
                || (a.Email != null && a.Email.ToLower().Contains(s))
            );
        }

        await foreach (
            var admin in query
                .OrderBy(a => a.Username)
                .AsAsyncEnumerable()
                .WithCancellation(cancellationToken)
        )
        {
            yield return admin;
        }
    }
}
