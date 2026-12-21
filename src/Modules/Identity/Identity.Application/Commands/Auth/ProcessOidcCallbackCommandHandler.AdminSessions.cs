using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Admin session completion for <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    /// <summary>
    /// Finishes an admin login through the shared <see cref="IExternalAdminSessionService"/>
    /// (lockout, suspension, hybrid IdP MFA trust, token issuance).
    /// </summary>
    private async Task<Result<OidcAuthResult>> CompleteAdminLoginAsync(
        Guid adminId,
        OidcUserInfo userInfo,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct,
        Identity.Domain.Entities.Admin? preloadedAdmin = null
    )
    {
        var admin = preloadedAdmin ?? await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
        if (
            admin is not null
            && !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                userInfo.TenantId,
                admin.TenantId,
                admin.Tenant,
                _tenantRepository,
                ct,
                userInfo.ProviderName,
                _idpRepository
            )
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var outcome = await _adminSessionService.CompleteLoginAsync(
            adminId,
            source: "oidc",
            trustIdpMfa: userInfo.TrustIdpMfa,
            mfaSatisfied: userInfo.MfaSatisfied,
            staySignedIn,
            ipAddress,
            ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<OidcAuthResult>(outcome.Error);

        var targetTenantCode = admin is null
            ? null
            : await ExternalProviderTenantPolicy.ResolveTenantCodeAsync(
                admin.TenantId,
                admin.Tenant,
                _tenantRepository,
                ct
            );

        return OidcAuthResult.FromExternalLogin(
            outcome.Value,
            userInfo.ProviderName,
            userInfo.Email
        ) with
        {
            TargetTenantId = admin?.TenantId,
            TargetTenantCode = targetTenantCode,
        };
    }
}
