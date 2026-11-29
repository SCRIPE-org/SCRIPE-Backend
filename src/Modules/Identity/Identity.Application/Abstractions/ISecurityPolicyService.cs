using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Single authoritative source of truth for effective tenant security policy, reconciling
/// recursive <see cref="TenantSettings"/> inheritance, edition entitlements, and platform defaults.
/// </summary>
public interface ISecurityPolicyService
{
    /// <summary>
    /// Computes the complete effective security policy for <paramref name="tenantId"/>
    /// (or platform fallback policy when <paramref name="tenantId"/> is null).
    /// </summary>
    Task<EffectiveSecurityPolicyDto> GetEffectivePolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the standardized API <see cref="PasswordPolicyDto"/> for <paramref name="tenantId"/>.
    /// </summary>
    Task<PasswordPolicyDto> GetPasswordPolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Walks <see cref="Tenant.ParentTenantId"/> up to 10 ancestor levels with cycle protection
    /// to return the nearest explicit <see cref="TenantSettings"/> record, if any.
    /// </summary>
    Task<TenantSettings?> GetEffectiveTenantSettingsAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );
}
