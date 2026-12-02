using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Services;

/// <summary>
/// Centralized enforcement of tenant vs. platform (global) identity provider boundaries,
/// <c>TenantSettings.IdentityProviderMode</c> (<c>"custom"</c> vs. <c>"inherit"</c>), slug
/// shadowing, verified-domain ownership, and active tenant health across SSO flows.
/// </summary>
public static partial class ExternalProviderTenantPolicy
{
    internal const string CustomMode = "custom";

    private static readonly Regex TenantIdPlaceholder = new(
        @"\{tenant-?id\}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100)
    );

    /// <summary>
    /// Replaces multi-tenant placeholder segments such as <c>{tenantid}</c> or <c>{tenant-id}</c>
    /// with <c>common</c> for discovery document resolution.
    /// </summary>
    public static string NormalizeDiscoveryAuthority(string authority) =>
        TenantIdPlaceholder.Replace(authority.Trim().TrimEnd('/'), "common");

    /// <summary>
    /// Returns <see langword="true"/> when the tenant explicitly opted out of inheriting global
    /// identity providers (<c>IdentityProviderMode == "custom"</c>).
    /// </summary>
    public static bool IsCustomIdpMode(TenantEntity? tenant) =>
        string.Equals(
            tenant?.Settings?.IdentityProviderMode?.Trim(),
            CustomMode,
            StringComparison.OrdinalIgnoreCase
        );

    /// <summary>
    /// Returns <see langword="true"/> when a tenant is absent (platform scope) or active, not deleted,
    /// and not suspended.
    /// </summary>
    public static bool IsTenantHealthy(TenantEntity? tenant) =>
        tenant is null || (tenant.IsActive && !tenant.IsDeleted && !tenant.IsSuspended);

    /// <summary>
    /// Enforces that a tenant-specific provider only serves principals of that exact tenant, and a
    /// global provider is rejected when the target tenant uses <c>"custom"</c> mode, is unhealthy, or
    /// actively shadows <paramref name="providerSlug"/> with its own tenant-scoped provider.
    /// </summary>
    public static async Task<bool> IsProviderAllowedForPrincipalAsync(
        Guid? providerTenantId,
        Guid? principalTenantId,
        TenantEntity? loadedTenant,
        ITenantRepository? tenantRepository,
        CancellationToken ct,
        string? providerSlug = null,
        IIdentityProviderRepository? idpRepository = null
    )
    {
        if (providerTenantId.HasValue)
            return principalTenantId.HasValue && principalTenantId.Value == providerTenantId.Value;

        if (!principalTenantId.HasValue)
            return true;

        var tenant = await ResolveTenantWithSettingsAsync(
            principalTenantId.Value,
            loadedTenant,
            tenantRepository,
            ct
        );
        if (!IsTenantHealthy(tenant) || IsCustomIdpMode(tenant))
            return false;

        if (idpRepository is not null && !string.IsNullOrWhiteSpace(providerSlug))
        {
            var shadowing = await idpRepository.GetBySlugAsync(
                providerSlug.Trim(),
                principalTenantId.Value,
                ct
            );
            if (shadowing is { IsDeleted: false })
                return false;
        }

        return true;
    }

    /// <summary>
    /// Verifies that <paramref name="email"/>'s domain matches an active, verified custom
    /// <see cref="Identity.Domain.Entities.TenantDomain"/> owned by <paramref name="tenantId"/>
    /// (platform principals without a tenant ID are always trusted).
    /// </summary>
    public static async Task<bool> IsEmailDomainVerifiedForTenantAsync(
        ITenantDomainRepository? tenantDomainRepository,
        Guid? tenantId,
        string? email,
        CancellationToken ct
    )
    {
        if (!tenantId.HasValue)
            return true;
        if (tenantDomainRepository is null || string.IsNullOrWhiteSpace(email))
            return false;

        var at = email.IndexOf('@');
        if (at < 0 || at >= email.Length - 1)
            return false;

        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        var record = await tenantDomainRepository.GetActiveVerifiedByDomainAsync(domain, ct);
        return record is not null && record.TenantId == tenantId.Value;
    }

    /// <summary>
    /// Filters administrator candidates to active, activated, non-deleted accounts belonging to healthy
    /// workspaces allowed to use <paramref name="providerTenantId"/> (and unshadowed <paramref name="providerSlug"/>).
    /// </summary>
    public static async Task<List<AdminEntity>> FilterAllowedAdminsAsync(
        IEnumerable<AdminEntity> admins,
        Guid? providerTenantId,
        Guid? targetTenantId,
        ITenantRepository? tenantRepository,
        CancellationToken ct,
        string? providerSlug = null,
        IIdentityProviderRepository? idpRepository = null
    )
    {
        var allowed = new List<AdminEntity>();
        foreach (var admin in admins)
        {
            if (
                !admin.IsActive
                || !admin.IsAccountActivated
                || admin.IsDeleted
                || (targetTenantId.HasValue && admin.TenantId != targetTenantId.Value)
                || !IsTenantHealthy(admin.Tenant)
            )
            {
                continue;
            }

            if (
                await IsProviderAllowedForPrincipalAsync(
                    providerTenantId,
                    admin.TenantId,
                    admin.Tenant,
                    tenantRepository,
                    ct,
                    providerSlug,
                    idpRepository
                )
            )
            {
                allowed.Add(admin);
            }
        }

        return allowed;
    }

    internal static async Task<string?> ResolveTenantCodeAsync(
        Guid? tenantId,
        TenantEntity? loadedTenant,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(loadedTenant?.Code))
            return loadedTenant.Code;
        if (!tenantId.HasValue || tenantRepository is null)
            return null;

        var fetched =
            await tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct)
            ?? await tenantRepository.GetByIdAsync(tenantId.Value, ct);
        return fetched?.Code;
    }

    private static async Task<TenantEntity?> ResolveTenantWithSettingsAsync(
        Guid tenantId,
        TenantEntity? loadedTenant,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (loadedTenant?.Settings is not null)
            return loadedTenant;

        if (tenantRepository is not null)
            return await tenantRepository.GetByIdWithSettingsAsync(tenantId, ct) ?? loadedTenant;

        return loadedTenant;
    }
}
