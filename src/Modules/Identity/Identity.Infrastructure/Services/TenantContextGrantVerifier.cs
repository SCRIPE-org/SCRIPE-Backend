using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Verifies current protected-admin state and the exact active Identity grant for a tenant context.
/// </summary>
public sealed class TenantContextGrantVerifier : ITenantContextGrantVerifier
{
    private readonly IAdminRepository _admins;
    private readonly IOperationalScopeGrantRepository _grants;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantContextGrantVerifier"/>.
    /// </summary>
    public TenantContextGrantVerifier(
        IAdminRepository admins,
        IOperationalScopeGrantRepository grants
    )
    {
        _admins = admins;
        _grants = grants;
    }

    /// <inheritdoc />
    public async Task<bool> HasActiveGrantAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        if (adminId == Guid.Empty || targetTenantId == Guid.Empty)
            return false;

        var admin = await _admins.GetByIdIgnoreFiltersAsync(adminId, ct);
        if (
            admin is null
            || admin.IsDeleted
            || !admin.IsActive
            || !admin.IsProtected
            || !admin.IsSuperAdmin
            || admin.TenantId.HasValue
        )
        {
            return false;
        }

        return await _grants.HasActiveTenantContextGrantAsync(adminId, targetTenantId, ct);
    }
}
