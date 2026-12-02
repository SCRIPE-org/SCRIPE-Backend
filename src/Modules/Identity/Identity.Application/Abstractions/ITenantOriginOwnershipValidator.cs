using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Application-layer boundary service verifying that a validated SSO destination origin
/// (custom domain or <c>.admin.</c> workspace subdomain) belongs to the authenticated principal's
/// tenant so controllers enforce cross-tenant isolation without injecting domain repositories.
/// </summary>
public interface ITenantOriginOwnershipValidator
{
    /// <summary>
    /// Validates <paramref name="originUri"/> ownership against <paramref name="principalTenantId"/>
    /// and <paramref name="principalTenantCode"/>, returning a forbidden <see cref="Error"/> on mismatch.
    /// </summary>
    Task<Error?> ValidateAsync(
        Uri originUri,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    );
}
