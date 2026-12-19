using Core.Application.Common;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Platform default branding fallback helpers for <see cref="ResolveTenantByDomainQueryHandler"/>.
/// </summary>
public sealed partial class ResolveTenantByDomainQueryHandler
{
    /// <summary>
    /// Returns canonical system-level branding defaults when no tenant is resolved.
    /// Used on base domain / localhost where no tenant context exists.
    /// </summary>
    private async Task<Result<PublicTenantBrandingDto>> ReturnSystemDefaults(CancellationToken ct)
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(null, ct);

        return GovernedAuthBrandingProjector.BuildPlatformDefaultBranding(
            sys,
            sys?.DefaultCompanyName ?? "SCRIPE",
            passwordPolicy,
            mode: "system"
        );
    }
}
