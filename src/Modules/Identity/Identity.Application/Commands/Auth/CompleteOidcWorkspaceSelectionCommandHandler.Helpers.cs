using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using AdminEntity = Identity.Domain.Entities.User;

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

    private async Task<Result<string?>> ResolveValidatedReturnOriginForChosenAsync(
        AdminEntity chosen,
        SsoTempLoginData loginData,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(loginData.ReturnOrigin))
            return Result.Success<string?>(null);

        if (
            !Uri.TryCreate(loginData.ReturnOrigin.Trim(), UriKind.Absolute, out var originUri)
            || !string.IsNullOrEmpty(originUri.UserInfo)
            || (originUri.Scheme != Uri.UriSchemeHttps && originUri.Scheme != Uri.UriSchemeHttp)
        )
        {
            return Result.Failure<string?>(
                Error.Forbidden("INVALID_RETURN_ORIGIN", "Return origin is not valid.")
            );
        }

        var normalizedOrigin = originUri.GetLeftPart(UriPartial.Authority);
        if (
            _redirectUriValidator is not null
            && !await _redirectUriValidator.IsAllowedAsync(normalizedOrigin, ct)
        )
        {
            return Result.Failure<string?>(
                Error.Forbidden("INVALID_RETURN_ORIGIN", "Return origin is not allowed.")
            );
        }

        var ownershipError = await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            originUri,
            chosen.TenantId,
            chosen.Tenant?.Code ?? loginData.TargetTenantCode,
            _tenantDomainRepository,
            ct,
            _tenancySettings?.Value
        );
        return ownershipError is not null
            ? Result.Failure<string?>(ownershipError)
            : Result.Success<string?>(normalizedOrigin);
    }

    private async Task<Result<IssuedHandoffHandle?>> TryCreateHandoffAsync(
        AdminEntity chosen,
        SsoTempLoginData loginData,
        OidcAuthResult baseResult,
        string protocol,
        string? validatedReturnOrigin,
        string sanitizedPath,
        CancellationToken ct
    )
    {
        // Hybrid-2FA MUST complete centrally on auth.scripe.org BEFORE minting a final handoff
        // ticket back to a verified custom domain or cross-origin workspace (#227/#228).
        if (
            baseResult.Requires2FA
            || _federationOptions?.Value.IsUnifiedHandoffActive != true
            || _handoffStore is null
            || string.IsNullOrWhiteSpace(validatedReturnOrigin)
        )
        {
            return Result.Success<IssuedHandoffHandle?>(null);
        }

        if (!AccountPrincipalTypes.IsValidFamily(baseResult.Type))
        {
            return Result.Failure<IssuedHandoffHandle?>(
                Error.Unauthorized(
                    ErrorCodes.SessionRevoked,
                    "Refusing to issue SSO handoff ticket with invalid principal type."
                )
            );
        }

        var handle = await _handoffStore.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = protocol,
                Purpose = ExternalAuthPurposes.Login,
                ReturnOrigin = validatedReturnOrigin,
                ReturnPath = sanitizedPath,
                TargetTenantId = chosen.TenantId,
                TargetTenantCode = chosen.Tenant?.Code ?? loginData.TargetTenantCode,
                StaySignedIn = baseResult.StaySignedIn,
                PrincipalType = baseResult.Type,
                ProviderName = baseResult.ProviderName,
                Email = baseResult.Email,
                ProviderKey = loginData.ProviderKey,
                IdentityProviderId = loginData.ProviderId,
                Requires2FA = false,
                TwoFactorPendingToken = null,
                AccessToken = baseResult.AccessToken,
                RefreshToken = baseResult.RefreshToken,
                ExpiresAt = baseResult.ExpiresAt,
                SubscriptionStatus = baseResult.SubscriptionStatus,
                GracePhase = baseResult.GracePhase,
                EditionName = baseResult.EditionName,
                MustChangePassword = baseResult.MustChangePassword,
                RequireMfaEnrollment = baseResult.RequireMfaEnrollment,
                BrowserBindingHash = loginData.BrowserBindingHash,
            },
            ct
        );
        return Result.Success<IssuedHandoffHandle?>(handle);
    }

    private async Task<Result<OidcAuthResult>> FinalizeWorkspaceSelectionResultAsync(
        AdminEntity chosen,
        SsoTempLoginData loginData,
        OidcAuthResult baseResult,
        string protocol,
        string? safeReturnOrigin,
        CancellationToken ct
    )
    {
        var sanitizedPath = ReturnPathSanitizer.Sanitize(loginData.ReturnPath);
        if (
            baseResult.Requires2FA
            && !string.IsNullOrWhiteSpace(baseResult.TwoFactorPendingToken)
            && (
                !string.IsNullOrWhiteSpace(safeReturnOrigin)
                || !string.IsNullOrWhiteSpace(loginData.BrowserBindingHash)
            )
            && _twoFactorTickets is not null
        )
        {
            await _twoFactorTickets.BindReturnContextAsync(
                baseResult.TwoFactorPendingToken,
                safeReturnOrigin,
                sanitizedPath,
                loginData.BrowserBindingHash,
                ct
            );
        }

        if (
            !baseResult.Requires2FA
            && _federationOptions?.Value.IsUnifiedHandoffActive == true
            && _handoffStore is not null
            && !string.IsNullOrEmpty(loginData.BrowserBindingHash)
            && string.IsNullOrWhiteSpace(safeReturnOrigin)
        )
        {
            return Result.Failure<OidcAuthResult>(
                Error.Forbidden(
                    "SSO_LOGIN_CSRF_MISMATCH",
                    "SSO login browser binding requires a validated return origin for unified handoff."
                )
            );
        }

        var issuedHandoffResult = await TryCreateHandoffAsync(
            chosen,
            loginData,
            baseResult,
            protocol,
            safeReturnOrigin,
            sanitizedPath,
            ct
        );
        if (issuedHandoffResult.IsFailure)
        {
            return Result.Failure<OidcAuthResult>(issuedHandoffResult.Error);
        }

        var issuedHandoff = issuedHandoffResult.Value;

        return Result.Success(
            baseResult with
            {
                AccessToken = issuedHandoff is not null ? string.Empty : baseResult.AccessToken,
                RefreshToken = issuedHandoff is not null ? string.Empty : baseResult.RefreshToken,
                ProviderKey = loginData.ProviderKey,
                IdentityProviderId = loginData.ProviderId,
                ReturnOrigin = safeReturnOrigin,
                ReturnPath = sanitizedPath,
                TargetTenantId = chosen.TenantId,
                TargetTenantCode = chosen.Tenant?.Code ?? loginData.TargetTenantCode,
                HandoffCode = issuedHandoff?.Code,
                HandoffState = issuedHandoff?.State,
                BrowserBindingHash = loginData.BrowserBindingHash,
            }
        );
    }

    private sealed class RedeemedMarker
    {
        public bool Used { get; set; } = true;
    }
}
