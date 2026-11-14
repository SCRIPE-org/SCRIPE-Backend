using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the User Repository component within the identity, billing, or system layers.
/// </summary>
public class UserRepository : Repository<User, Guid>, IUserRepository
{
    public UserRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<User?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        // Do NOT use AsNoTracking here - the login handler needs to update FailedLoginAttempts
        // IgnoreQueryFilters: This method is called during unauthenticated login flows
        // where CurrentTenantId is null, causing the global tenant filter to silently
        // exclude ALL tenant-scoped users.
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Username == identifier || u.Email == identifier, ct);
    }

    public async Task<User?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: called from unauthenticated flows (password reset, SSO callback)
        // where the ambient tenant filter would otherwise silently exclude every tenant-scoped
        // user. When tenantId is supplied, the explicit filter below re-scopes the search —
        // see SF-1 (SSO auto-link must never resolve to another tenant's account).
        var query = AsNoTracking().IgnoreQueryFilters().Where(u => u.Email == email);

        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        return await query.FirstOrDefaultAsync(ct);
    }

    public async Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.PhoneNumber == phone, ct);
    }

    public Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken ct = default)
    {
        return GetByPhoneAsync(phoneNumber, ct);
    }

    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(
                u => u.Username == username && (!excludeId.HasValue || u.Id != excludeId.Value),
                ct
            );
    }

    public async Task<bool> EmailExistsAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(
                u => u.Email == email && (!excludeId.HasValue || u.Id != excludeId.Value),
                ct
            );
    }

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking();

        // Apply tenant filtering if specified
        // accessibleTenantIds = null means no restriction (super admin)
        // accessibleTenantIds = empty means no access
        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return (Array.Empty<User>(), 0);
            }

            // Filter users by TenantId (all users are tenant-scoped)
            query = query.Where(new UserByTenantScopeSpec(accessibleTenantIds));
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new UserSearchSpec(search));

        if (isActive.HasValue)
            query = query.Where(new UserStatusSpec(isActive.Value));

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    )
    {
        // Users are tenant-owned and cannot appear in the platform-owned (null-tenant) scope.
        // For a tenant lookup, the registry's exact hierarchy set replaces the narrower ambient
        // home-tenant filter. Restore soft-delete and that exact tenant predicate before search/count.
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0)
        {
            return (Array.Empty<User>(), 0);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = AsNoTrackingIgnoreFilters()
            .Where(user => accessibleTenantIds.Contains(user.TenantId));

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new UserSearchSpec(search, emailSearchAliases));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<User>(), totalCount);
        }

        var items = await query
            .OrderByDescending(user => user.CreatedAt)
            .ThenBy(user => user.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<User?> GetLookupByIdAsync(
        Guid userId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0)
        {
            return null;
        }

        return await AsNoTrackingIgnoreFilters()
            .Where(user => accessibleTenantIds.Contains(user.TenantId))
            .FirstOrDefaultAsync(user => user.Id == userId, ct);
    }

    public async Task<IReadOnlyList<User>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0 || naturalKeys.Count == 0)
        {
            return [];
        }

        var lowered = naturalKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (lowered.Count == 0)
        {
            return [];
        }

        return await AsNoTrackingIgnoreFilters()
            .Where(user =>
                accessibleTenantIds.Contains(user.TenantId)
                && (
                    (user.Email != null && lowered.Contains(user.Email.ToLower()))
                    || lowered.Contains(user.Username.ToLower())
                )
            )
            .ToListAsync(ct);
    }

    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? currentStatus = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Where(new NotDeletedSpec<User>());

        // Apply Tenant Scope
        if (allowedTenantIds != null)
        {
            var allowedSet = allowedTenantIds.ToList();
            query = query.Where(new UserByTenantScopeSpec(allowedSet));
        }

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(new ByIdsSpec<User>(idList));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
                query = query.Where(new UserSearchSpec(search));

            // Apply current status filter
            if (currentStatus.HasValue)
                query = query.Where(new UserStatusSpec(currentStatus.Value));
        }

        // Use ExecuteUpdateAsync for efficient bulk update
        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(u => u.IsActive, isActive),
            ct
        );
    }

    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Where(new NotDeletedSpec<User>());

        // Apply Tenant Scope
        if (allowedTenantIds != null)
        {
            var allowedSet = allowedTenantIds.ToList();
            query = query.Where(new UserByTenantScopeSpec(allowedSet));
        }

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(new ByIdsSpec<User>(idList));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
                query = query.Where(new UserSearchSpec(search));

            // Apply status filter
            if (isActive.HasValue)
                query = query.Where(new UserStatusSpec(isActive.Value));
        }

        // Soft delete: Set IsDeleted = true
        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(u => u.IsDeleted, true),
            ct
        );
    }

    public async Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    )
    {
        var tenantIdList = tenantIds.ToList();
        if (tenantIdList.Count == 0)
            return 0;

        return await AsQueryable()
            .Where(new NotDeletedSpec<User>().And(new UserByTenantScopeSpec(tenantIdList)))
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, true)
                        .SetProperty(u => u.DeletedAt, DateTime.UtcNow)
                        .SetProperty(u => u.DeletedBy, deletedBy),
                ct
            );
    }

    /// <summary>
    /// Lightweight count — NO Include(), NO entity loading, just SELECT COUNT(*).
    /// </summary>
    public async Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().AsQueryable(); // NO Include()!

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new UserByTenantScopeSpec(accessibleTenantIds));
        }

        if (isActive.HasValue)
            query = query.Where(new UserStatusSpec(isActive.Value));

        return await query.CountAsync(ct);
    }
}
