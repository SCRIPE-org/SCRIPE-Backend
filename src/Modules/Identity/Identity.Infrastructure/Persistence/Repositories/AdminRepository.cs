using Core.Application.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for managing <see cref="Admin"/> accounts, role assignments, and tenant-scoped queries.
/// </summary>
public partial class AdminRepository : Repository<Admin, Guid>, IAdminRepository
{
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRepository"/> class.
    /// </summary>
    public AdminRepository(IdentityDbContext context, ICurrentUser currentUser)
        : base(context)
    {
        _currentUser = currentUser;
    }

    /// <summary>
    /// Retrieves a tracked administrator and tenant by username or email for login state updates.
    /// </summary>
    public async Task<Admin?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        // Tracked intentionally so login handlers can record FailedLoginAttempts;
        // bypasses ambient tenant filter during pre-auth lookups while excluding soft-deleted rows.
        using var _ = BeginPreAuthLookup("AdminRepository.GetByUsernameOrEmail");
        var trimmed = identifier.Trim();
        var normalized = trimmed.ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(
                a =>
                    !a.IsDeleted
                    && (a.Username.ToLower() == normalized || a.Email.ToLower() == normalized),
                ct
            );
    }

    /// <summary>
    /// Retrieves a tracked administrator scoped strictly to the resolved login tenant (or platform scope when null).
    /// </summary>
    public async Task<Admin?> GetByIdentifierForLoginAsync(
        string identifier,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Bypasses global filter during unauthenticated login and applies explicit domain isolation.
        using var _ = BeginPreAuthLookup("AdminRepository.GetByIdentifierForLogin");
        var normalized = identifier.Trim().ToLowerInvariant();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted);

        query = tenantId.HasValue
            ? query.Where(a => a.TenantId == tenantId.Value)
            : query.Where(a => a.TenantId == null);

        return await query
            .Where(a => a.Username.ToLower() == normalized || a.Email.ToLower() == normalized)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked administrator by email within an explicit scope: the given tenant, or the platform
    /// scope (<c>TenantId == null</c>) when <paramref name="tenantId"/> is null. Ambient tenant query filters are
    /// bypassed (anonymous SSO callbacks carry no tenant context) and soft-deleted rows are excluded explicitly.
    /// </summary>
    public async Task<Admin?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("AdminRepository.GetByEmail");
        var normalized = email.Trim().ToLowerInvariant();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.Email.ToLower() == normalized);

        query = tenantId.HasValue
            ? query.Where(a => a.TenantId == tenantId.Value)
            : query.Where(a => a.TenantId == null);

        return await query.FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Stamps <c>LastLoginAt</c> with a single set-based UPDATE so the synthetic role graph loaded for token
    /// issuance (<c>Guid.Empty</c> AdminRoles) is never attached to the change tracker.
    /// </summary>
    public async Task UpdateLastLoginAtAsync(
        Guid adminId,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("AdminRepository.UpdateLastLoginAt");
        await DbSet
            .IgnoreQueryFilters()
            .Where(a => a.Id == adminId && !a.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.LastLoginAt, utcNow), ct);
    }

    /// <inheritdoc />
    public async Task RecordSuccessfulSessionAsync(
        Guid adminId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("AdminRepository.RecordSuccessfulSession");
        var query = DbSet
            .IgnoreQueryFilters()
            .Where(a => a.Id == adminId && !a.IsDeleted);

        if (recordLoginActivity && markPasswordExpired)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.LastLoginAt, utcNow)
                        .SetProperty(a => a.FailedLoginAttempts, 0)
                        .SetProperty(a => a.LockoutEnd, (DateTime?)null)
                        .SetProperty(a => a.MustChangePassword, true)
                        .SetProperty(a => a.RowVersion, Guid.NewGuid().ToByteArray()),
                ct
            );
            return;
        }

        if (recordLoginActivity)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.LastLoginAt, utcNow)
                        .SetProperty(a => a.FailedLoginAttempts, 0)
                        .SetProperty(a => a.LockoutEnd, (DateTime?)null)
                        .SetProperty(a => a.RowVersion, Guid.NewGuid().ToByteArray()),
                ct
            );
            return;
        }

        await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(a => a.MustChangePassword, true)
                    .SetProperty(a => a.RowVersion, Guid.NewGuid().ToByteArray()),
            ct
        );
    }

    /// <summary>
    /// Checks whether a username is already taken globally across all tenants, optionally excluding an administrator ID.
    /// </summary>
    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // IX_Admins_Username is globally unique across tenants; bypass ambient tenant filters.
        using var _ = BeginPreAuthLookup("AdminRepository.UsernameExists");
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                a =>
                    !a.IsDeleted
                    && a.Username == username
                    && (!excludeId.HasValue || a.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Retrieves an untracked administrator bypassing ambient filters for validation prior to ExecuteUpdate calls.
    /// </summary>
    public async Task<Admin?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a tracked administrator by ID bypassing ambient tenant query filters.
    /// </summary>
    public async Task<Admin?> GetByIdTrackedIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters().FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a tracked administrator with tenant metadata for account setup completion.
    /// </summary>
    public async Task<Admin?> GetByIdForAccountSetupAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryableIgnoreFilters()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    /// <summary>
    /// Checks whether a non-deleted administrator exists by ID bypassing ambient tenant filters.
    /// </summary>
    public async Task<bool> ExistsIgnoreFiltersAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters().Where(a => a.Id == id && !a.IsDeleted);

        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }

        return await query.AnyAsync(ct);
    }

    /// <summary>
    /// Filters the supplied administrator IDs down to existing non-deleted records within optional tenant scope.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetExistingIdsIgnoreFiltersAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var query = AsNoTrackingIgnoreFilters().Where(a => ids.Contains(a.Id) && !a.IsDeleted);

        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }

        return await query.Select(a => a.Id).ToListAsync(ct);
    }

    private static IDisposable BeginPreAuthLookup(string operation) =>
        RlsElevationScope.BeginAmbient(RlsElevationReason.PreAuthLookup, operation);
}
