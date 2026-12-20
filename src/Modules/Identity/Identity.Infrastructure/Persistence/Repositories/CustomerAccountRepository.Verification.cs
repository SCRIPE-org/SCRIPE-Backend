using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tracked, tenant-aware email and phone verification lookup queries for <see cref="CustomerAccountRepository"/>.
/// </summary>
public partial class CustomerAccountRepository
{
    /// <inheritdoc />
    public async Task<CustomerAccount?> GetByEmailForVerificationAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByEmailForVerification");
        var normalized = email.Trim().ToLowerInvariant();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Where(u =>
                !u.IsDeleted
                && u.IsActive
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

        return await query
            .OrderBy(u => u.IsEmailVerified)
            .ThenBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<CustomerAccount?> GetByPhoneForVerificationAsync(
        string phoneNumber,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuthLookup("CustomerAccountRepository.GetByPhoneForVerification");
        var normalized = phoneNumber.Trim();
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(u => u.Tenant)
            .Where(u =>
                !u.IsDeleted
                && u.IsActive
                && u.PhoneNumber == normalized
                && (
                    u.Tenant == null
                    || (u.Tenant.IsActive && !u.Tenant.IsSuspended && !u.Tenant.IsDeleted)
                )
            );

        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        return await query
            .OrderBy(u => u.IsPhoneVerified)
            .ThenBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }
}
