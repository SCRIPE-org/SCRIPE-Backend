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
/// EF Core repository for managing <see cref="CustomerAccount"/> accounts and authentication queries.
/// </summary>
public partial class CustomerAccountRepository
    : Repository<CustomerAccount, Guid>,
        ICustomerAccountRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomerAccountRepository"/> class.
    /// </summary>
    public CustomerAccountRepository(IdentityDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a tracked customer account and tenant by username or email, bypassing ambient tenant filters for login flows.
    /// </summary>
    public async Task<CustomerAccount?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        // Tracked intentionally so login handlers can record FailedLoginAttempts.
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByUsernameOrEmail");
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

    /// <summary>
    /// Retrieves a customer account by email without tracking, optionally scoped to a specific tenant.
    /// </summary>
    public async Task<CustomerAccount?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByEmail");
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
    public async Task<CustomerAccount?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByEmailForPasswordReset");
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
    public async Task<CustomerAccount?> GetByIdIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<CustomerAccount?> GetByIdTrackedWithTenantAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByIdTrackedWithTenant");
        return await AsQueryableIgnoreFilters()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomerAccount>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.FindByEmailAcrossTenants");
        var normalized = email.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Where(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == normalized)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a customer account by phone number without tracking, bypassing ambient tenant filters.
    /// </summary>
    public async Task<CustomerAccount?> GetByPhoneAsync(
        string phone,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByPhone");
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.PhoneNumber == phone, ct);
    }

    /// <summary>
    /// Retrieves a customer account by phone number without tracking (alias for <see cref="GetByPhoneAsync"/>).
    /// </summary>
    public Task<CustomerAccount?> GetByPhoneNumberAsync(
        string phoneNumber,
        CancellationToken ct = default
    )
    {
        return GetByPhoneAsync(phoneNumber, ct);
    }

    /// <summary>
    /// Checks whether a username is already registered across all tenants, optionally excluding a customer account ID.
    /// </summary>
    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.UsernameExists");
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
    /// Checks whether an email address is already registered across all tenants, optionally excluding a customer account ID.
    /// </summary>
    public async Task<bool> EmailExistsAsync(
        string email,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.EmailExists");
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
    /// Counts customer accounts matching the optional status and tenant-scope filters without loading entities.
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
            query = query.Where(new CustomerAccountByTenantScopeSpec(accessibleTenantIds));
        }

        if (isActive.HasValue)
            query = query.Where(new CustomerAccountStatusSpec(isActive.Value));

        return await query.CountAsync(ct);
    }

    /// <inheritdoc />
    public void MarkPasswordCredentialsUpdated(CustomerAccount customerAccount)
    {
        var trackedLocal = Context
            .Set<CustomerAccount>()
            .Local.FirstOrDefault(u => u.Id == customerAccount.Id);
        if (trackedLocal is not null && !ReferenceEquals(trackedLocal, customerAccount))
        {
            trackedLocal.PasswordHash = customerAccount.PasswordHash;
            trackedLocal.PasswordLastChanged = customerAccount.PasswordLastChanged;
            trackedLocal.MustChangePassword = customerAccount.MustChangePassword;
            trackedLocal.FailedLoginAttempts = customerAccount.FailedLoginAttempts;
            trackedLocal.LockoutEnd = customerAccount.LockoutEnd;
            return;
        }

        var entry = Context.Entry(customerAccount);
        if (entry.State == EntityState.Detached)
        {
            customerAccount.Tenant = null!;
            Context.Attach(customerAccount);
            entry = Context.Entry(customerAccount);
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
