using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Verifies current protected-user state and the exact active Identity grant for a tenant context.
/// </summary>
public sealed class TenantContextGrantVerifier : ITenantContextGrantVerifier
{
    private readonly IUserRepository _users;
    private readonly IOperationalScopeGrantRepository _grants;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantContextGrantVerifier"/>.
    /// </summary>
    public TenantContextGrantVerifier(
        IUserRepository users,
        IOperationalScopeGrantRepository grants
    )
    {
        _users = users;
        _grants = grants;
    }

    /// <inheritdoc />
    public async Task<bool> HasActiveGrantAsync(
        Guid userId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        if (userId == Guid.Empty || targetTenantId == Guid.Empty)
            return false;

        var user = await _users.GetByIdIgnoreFiltersAsync(userId, ct);
        if (
            user is null
            || user.IsDeleted
            || !user.IsActive
            || !user.IsProtected
            || !user.IsSuperUser
            || user.TenantId.HasValue
        )
        {
            return false;
        }

        return await _grants.HasActiveTenantContextGrantAsync(userId, targetTenantId, ct);
    }
}
