using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// User session completion for <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    /// <summary>
    /// Finishes a user login through the shared <see cref="IExternalUserSessionService"/>
    /// (lockout, suspension, hybrid IdP MFA trust, token issuance).
    /// </summary>
    private async Task<Result<OidcAuthResult>> CompleteUserLoginAsync(
        Guid userId,
        OidcUserInfo userInfo,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct,
        Identity.Domain.Entities.User? preloadedUser = null
    )
    {
        var user = preloadedUser ?? await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
        if (
            user is not null
            && !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                userInfo.TenantId,
                user.TenantId,
                user.Tenant,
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

        var outcome = await _userSessionService.CompleteLoginAsync(
            userId,
            source: "oidc",
            trustIdpMfa: userInfo.TrustIdpMfa,
            mfaSatisfied: userInfo.MfaSatisfied,
            staySignedIn,
            ipAddress,
            ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<OidcAuthResult>(outcome.Error);

        var targetTenantCode = user is null
            ? null
            : await ExternalProviderTenantPolicy.ResolveTenantCodeAsync(
                user.TenantId,
                user.Tenant,
                _tenantRepository,
                ct
            );

        return OidcAuthResult.FromExternalLogin(
            outcome.Value,
            userInfo.ProviderName,
            userInfo.Email
        ) with
        {
            TargetTenantId = user?.TenantId,
            TargetTenantCode = targetTenantCode,
        };
    }
}
