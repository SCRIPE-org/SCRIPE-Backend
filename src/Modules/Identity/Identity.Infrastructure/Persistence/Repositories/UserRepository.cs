using Core.Domain.RowLevelSecurity;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for managing <see cref="User"/> accounts and authentication queries.
/// </summary>
public partial class UserRepository : Repository<User, Guid>, IUserRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserRepository"/> class.
    /// </summary>
    public UserRepository(IdentityDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a tracked user and tenant by username or email, bypassing ambient tenant filters for login flows.
    /// </summary>
    public async Task<User?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        // Tracked intentionally so login handlers can record FailedLoginAttempts.
        using var _ = BeginPreAuthLookup("UserRepository.GetByUsernameOrEmail");
        var normalized = identifier.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(
                u =>
                    !u.IsDeleted
                    && (
                        u.Username.ToLower() == normalized
                        || (u.Email != null && u.Email.ToLower() == normalized)
                    ),
                ct
            );
    }

    /// <inheritdoc />
    public async Task RecordSuccessfulSessionAsync(
        Guid userId,
        DateTime utcNow,
        bool recordLoginActivity,
        bool markPasswordExpired,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.RecordSuccessfulSession");
        var query = DbSet
            .IgnoreQueryFilters()
            .Where(u => u.Id == userId && !u.IsDeleted);

        if (recordLoginActivity && markPasswordExpired)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.LastLoginAt, utcNow)
                        .SetProperty(u => u.FailedLoginAttempts, 0)
                        .SetProperty(u => u.LockoutEnd, (DateTime?)null)
                        .SetProperty(u => u.MustChangePassword, true)
                        .SetProperty(u => u.RowVersion, Guid.NewGuid().ToByteArray()),
                ct
            );
            return;
        }

        if (recordLoginActivity)
        {
            await query.ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.LastLoginAt, utcNow)
                        .SetProperty(u => u.FailedLoginAttempts, 0)
                        .SetProperty(u => u.LockoutEnd, (DateTime?)null)
                        .SetProperty(u => u.RowVersion, Guid.NewGuid().ToByteArray()),
                ct
            );
            return;
        }

        await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(u => u.MustChangePassword, true)
                    .SetProperty(u => u.RowVersion, Guid.NewGuid().ToByteArray()),
            ct
        );
    }

    /// <summary>
    /// Retrieves a user by email without tracking, optionally scoped to a specific tenant.
    /// </summary>
    public async Task<User?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByEmail");
        var normalized = email.Trim().ToLowerInvariant();
        var query = AsNoTracking()
            .IgnoreQueryFilters()
            .Where(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == normalized);

        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        return await query.FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<User?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByEmailForPasswordReset");
        var normalized = email.Trim().ToLowerInvariant();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Where(u =>
                !u.IsDeleted
                && u.IsActive
                && u.IsAccountActivated
                && u.Email != null
                && u.Email.ToLower() == normalized
                && (
                    u.Tenant == null
                    || (u.Tenant.IsActive && !u.Tenant.IsSuspended && !u.Tenant.IsDeleted)
                )
            );

        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        return await query.OrderBy(u => u.CreatedAt).FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<User?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<User?> GetByIdTrackedWithTenantAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByIdTrackedWithTenant");
        return await AsQueryableIgnoreFilters()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<User>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.FindByEmailAcrossTenants");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Where(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == normalized)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a user by phone number without tracking, bypassing ambient tenant filters.
    /// </summary>
    public async Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default)
    {
        using var _ = BeginPreAuthLookup("UserRepository.GetByPhone");
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.PhoneNumber == phone, ct);
    }

    /// <summary>
    /// Retrieves a user by phone number without tracking (alias for <see cref="GetByPhoneAsync"/>).
    /// </summary>
    public Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken ct = default)
    {
        return GetByPhoneAsync(phoneNumber, ct);
    }

    /// <summary>
    /// Checks whether a username is already registered across all tenants, optionally excluding a user ID.
    /// </summary>
    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.UsernameExists");
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(
                u =>
                    !u.IsDeleted
                    && u.Username == username
                    && (!excludeId.HasValue || u.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Checks whether an email address is already registered across all tenants, optionally excluding a user ID.
    /// </summary>
    public async Task<bool> EmailExistsAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("UserRepository.EmailExists");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(
                u =>
                    !u.IsDeleted
                    && u.Email != null
                    && u.Email.ToLower() == normalized
                    && (!excludeId.HasValue || u.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Counts users matching the optional status and tenant-scope filters without loading entities.
    /// </summary>
    public async Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().AsQueryable();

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

    /// <inheritdoc />
    public void MarkPasswordCredentialsUpdated(User user)
    {
        var trackedLocal = Context.Set<User>().Local.FirstOrDefault(u => u.Id == user.Id);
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
            user.Tenant = null!;
            Context.Attach(user);
            entry = Context.Entry(user);
            entry.Property(u => u.PasswordHash).IsModified = true;
            entry.Property(u => u.PasswordLastChanged).IsModified = true;
            entry.Property(u => u.MustChangePassword).IsModified = true;
            entry.Property(u => u.FailedLoginAttempts).IsModified = true;
            entry.Property(u => u.LockoutEnd).IsModified = true;
        }
    }

    private static IDisposable BeginPreAuthLookup(string operation) =>
        RlsElevationScope.BeginAmbient(RlsElevationReason.PreAuthLookup, operation);
}
