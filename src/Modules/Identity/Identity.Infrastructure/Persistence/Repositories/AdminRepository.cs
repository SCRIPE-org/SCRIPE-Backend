using Core.Application.Abstractions;
using Core.Infrastructure.Persistence;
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
        // Tracked intentionally so login handlers can record FailedLoginAttempts.
        return await AsQueryable()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Username == identifier || a.Email == identifier, ct);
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
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted);

        query = tenantId.HasValue
            ? query.Where(a => a.TenantId == tenantId.Value)
            : query.Where(a => a.TenantId == null);

        return await query
            .Where(a => a.Username == identifier || a.Email == identifier)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves a tracked administrator by email, prioritizing platform accounts when no tenant is specified.
    /// </summary>
    public async Task<Admin?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Include(a => a.Tenant);

        if (tenantId.HasValue)
        {
            return await query.FirstOrDefaultAsync(
                a => a.TenantId == tenantId.Value && a.Email == email,
                ct
            );
        }

        return await query
            .Where(a => a.Email == email)
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Checks whether a username is already taken, optionally excluding an administrator ID.
    /// </summary>
    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                a => a.Username == username && (!excludeId.HasValue || a.Id != excludeId.Value),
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
}
