using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verified-domain SAML auto-link and unified handoff issuance helpers for
/// <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>.
/// </summary>
public sealed partial class CompleteOidcWorkspaceSelectionCommandHandler
{
    private async Task<bool> CanAutoLinkSelectedWorkspaceAsync(
        AdminEntity chosen,
        SsoTempLoginData loginData,
        CancellationToken ct
    )
    {
        if (
            !loginData.AllowVerifiedDomainAutoLink
            || !string.Equals(loginData.Protocol, "saml", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        if (chosen.TenantId is null)
            return true;

        var at = loginData.Email.IndexOf('@');
        if (at < 0 || at >= loginData.Email.Length - 1 || _tenantDomainRepository is null)
            return false;

        var domain = loginData.Email[(at + 1)..].Trim().ToLowerInvariant();
        var domainRecord = await _tenantDomainRepository.GetActiveVerifiedByDomainAsync(domain, ct);
        return domainRecord is not null && domainRecord.TenantId == chosen.TenantId.Value;
    }

    private async Task<IssuedHandoffHandle?> TryCreateHandoffAsync(
        AdminEntity chosen,
        SsoTempLoginData loginData,
        OidcAuthResult baseResult,
        string protocol,
        string sanitizedPath,
        CancellationToken ct
    )
    {
        if (
            _federationOptions?.Value.IsUnifiedHandoffActive != true
            || _handoffStore is null
            || string.IsNullOrWhiteSpace(loginData.ReturnOrigin)
        )
        {
            return null;
        }

        return await _handoffStore.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = protocol,
                Purpose = ExternalAuthPurposes.Login,
                ReturnOrigin = loginData.ReturnOrigin,
                ReturnPath = sanitizedPath,
                TargetTenantId = chosen.TenantId,
                TargetTenantCode = chosen.Tenant?.Code ?? loginData.TargetTenantCode,
                StaySignedIn = baseResult.StaySignedIn,
                PrincipalType = baseResult.Type,
                ProviderName = baseResult.ProviderName,
                Email = baseResult.Email,
                ProviderKey = loginData.ProviderKey,
                IdentityProviderId = loginData.ProviderId,
                Requires2FA = baseResult.Requires2FA,
                TwoFactorPendingToken = baseResult.TwoFactorPendingToken,
                AccessToken = baseResult.AccessToken,
                RefreshToken = baseResult.RefreshToken,
                ExpiresAt = baseResult.ExpiresAt,
                SubscriptionStatus = baseResult.SubscriptionStatus,
                GracePhase = baseResult.GracePhase,
                EditionName = baseResult.EditionName,
                MustChangePassword = baseResult.MustChangePassword,
                RequireMfaEnrollment = baseResult.RequireMfaEnrollment,
            },
            ct
        );
    }

    private sealed class RedeemedMarker
    {
        public bool Used { get; set; } = true;
    }
}
