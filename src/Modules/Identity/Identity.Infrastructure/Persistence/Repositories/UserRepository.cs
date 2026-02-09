using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class UserRepository : Repository<User, Guid>, IUserRepository
{
    public UserRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        // Do NOT use AsNoTracking here - the login handler needs to update FailedLoginAttempts
        return await AsQueryable().FirstOrDefaultAsync(u => u.Username == username, ct);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);
    }

    public async Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(u => u.PhoneNumber == phone, ct);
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

            // Filter users by TenantId (include null = global users if needed)
            query = query.Where(u =>
                u.TenantId.HasValue && accessibleTenantIds.Contains(u.TenantId.Value)
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            var searchLower = search.ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(searchLower)
                || u.Email.ToLower().Contains(searchLower)
                || (u.FirstName != null && u.FirstName.ToLower().Contains(searchLower))
                || (u.LastName != null && u.LastName.ToLower().Contains(searchLower))
            );
        }

        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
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
        var query = AsQueryable().Where(u => !u.IsDeleted);

        // Apply Tenant Scope
        if (allowedTenantIds != null)
        {
            var allowedSet = allowedTenantIds.ToList();
            // Only include users who HAVE a TenantId AND that TenantId is in the allowed set.
            query = query.Where(u => u.TenantId.HasValue && allowedSet.Contains(u.TenantId.Value));
        }

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(u => idList.Contains(u.Id));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(u =>
                    u.Username.ToLower().Contains(searchLower)
                    || u.Email.ToLower().Contains(searchLower)
                    || (u.FirstName != null && u.FirstName.ToLower().Contains(searchLower))
                    || (u.LastName != null && u.LastName.ToLower().Contains(searchLower))
                );
            }

            // Apply current status filter
            if (currentStatus.HasValue)
            {
                query = query.Where(u => u.IsActive == currentStatus.Value);
            }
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
        var query = AsQueryable().Where(u => !u.IsDeleted);

        // Apply Tenant Scope
        if (allowedTenantIds != null)
        {
            var allowedSet = allowedTenantIds.ToList();
            // Only include users who HAVE a TenantId AND that TenantId is in the allowed set.
            query = query.Where(u => u.TenantId.HasValue && allowedSet.Contains(u.TenantId.Value));
        }

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(u => idList.Contains(u.Id));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(u =>
                    u.Username.ToLower().Contains(searchLower)
                    || u.Email.ToLower().Contains(searchLower)
                    || (u.FirstName != null && u.FirstName.ToLower().Contains(searchLower))
                    || (u.LastName != null && u.LastName.ToLower().Contains(searchLower))
                );
            }

            // Apply status filter
            if (isActive.HasValue)
            {
                query = query.Where(u => u.IsActive == isActive.Value);
            }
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
            .Where(u =>
                !u.IsDeleted && u.TenantId.HasValue && tenantIdList.Contains(u.TenantId.Value)
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, true)
                        .SetProperty(u => u.DeletedAt, DateTime.UtcNow)
                        .SetProperty(u => u.DeletedBy, deletedBy),
                ct
            );
    }
}
