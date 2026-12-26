using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Enforces tenant-to-origin and platform-to-origin binding for administrator login and
/// session refresh operations so credentials and refresh tokens cannot be redeemed across
/// tenant boundaries or used by platform administrators on tenant-branded origins.
/// </summary>
public interface IAuthOriginPolicyEvaluator
{
    /// <summary>
    /// Validates that an administrator login attempt arriving from <paramref name="requestOrigin"/>
    /// is permitted for the target principal's tenant scope.
    /// </summary>
    Task<Error?> ValidateAdminLoginOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates that a customer account login attempt arriving from <paramref name="requestOrigin"/>
    /// is permitted for the target principal's tenant scope.
    /// </summary>
    Task<Error?> ValidateCustomerAccountLoginOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates that a session refresh request arriving from <paramref name="requestOrigin"/>
    /// matches the refresh token principal's tenant or platform boundary.
    /// </summary>
    Task<Error?> ValidateRefreshOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        bool isAdmin,
        CancellationToken ct = default
    );
}
