using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Shared fail-closed origin validation, tenant-domain ownership enforcement, and post-MFA
/// <see cref="ExternalAuthHandoffTicket"/> minting used by <see cref="Verify2FACommandHandler"/>,
/// <see cref="VerifyCustomerAccount2FACommandHandler"/>, <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>,
/// and the central OIDC / SAML callback controllers.
/// </summary>
public static class PostMfaHandoffHelper
{
    /// <summary>Validated destination origin and sanitized return path for a post-MFA handoff.</summary>
    public sealed record ValidatedHandoffOrigin(string Origin, string ReturnPath);

    /// <summary>Completed session payload encapsulated into a single-use post-MFA handoff ticket.</summary>
    public sealed record HandoffSessionPayload(
        string Protocol,
        string PrincipalType,
        Guid? TenantId,
        string? TenantCode,
        string? Email,
        string AccessToken,
        string RefreshToken,
        DateTime ExpiresAt,
        bool StaySignedIn,
        bool MustChangePassword,
        bool RequireMfaEnrollment,
        string? SubscriptionStatus = null,
        string? GracePhase = null,
        string? EditionName = null,
        string? BrowserBindingHash = null
    );

    /// <summary>
    /// Returns <see langword="true"/> only when <paramref name="source"/> identifies a federated SSO
    /// primary factor (<c>oidc</c>, <c>oauth2</c>, or <c>saml</c>).
    /// </summary>
    public static bool IsFederatedSsoSource(string? source) =>
        string.Equals(source, "oidc", StringComparison.OrdinalIgnoreCase)
        || string.Equals(source, "oauth2", StringComparison.OrdinalIgnoreCase)
        || string.Equals(source, "saml", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Validates an optional cross-origin <paramref name="requestedReturnOrigin"/> against
    /// <see cref="IExternalRedirectUriValidator"/> and enforces tenant-domain / tenant-workspace
    /// isolation so a verified session can never be handed off to another tenant's origin.
    /// </summary>
    public static async Task<Result<ValidatedHandoffOrigin?>> ValidateForPrincipalAsync(
        string? requestedReturnOrigin,
        string? requestedReturnPath,
        bool isPendingPath,
        Guid? principalTenantId,
        string? principalTenantCode,
        CentralFederationOptions? federationOptions,
        IExternalAuthHandoffStore? handoffStore,
        IExternalRedirectUriValidator? redirectUriValidator,
        ITenantDomainRepository? tenantDomainRepository,
        CancellationToken ct,
        TwoFactorPendingTicket? pendingTicket = null,
        Core.Application.Settings.TenancySettings? tenancySettings = null
    )
    {
        if (string.IsNullOrWhiteSpace(requestedReturnOrigin))
            return Result.Success<ValidatedHandoffOrigin?>(null);

        if (
            !isPendingPath
            || (pendingTicket is not null && !IsFederatedSsoSource(pendingTicket.Source))
        )
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden(
                    "HANDOFF_REQUIRES_PENDING_TICKET",
                    "Cross-origin post-MFA handoff requires a pending federated SSO authentication ticket."
                )
            );
        }

        if (federationOptions?.IsUnifiedHandoffActive != true || handoffStore is null)
            return Result.Success<ValidatedHandoffOrigin?>(null);

        var trimmed = requestedReturnOrigin.Trim();
        if (
            trimmed.Length > 2000
            || !AuthOriginValidation.TryParseStrictOrigin(
                trimmed,
                out var uri,
                out var normalizedOrigin,
                allowTrailingSlash: false
            )
            || uri is null
        )
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden("INVALID_RETURN_ORIGIN", "Return origin is not valid.")
            );
        }
        if (
            !string.IsNullOrWhiteSpace(pendingTicket?.ReturnOrigin)
            && !string.Equals(
                normalizedOrigin,
                pendingTicket.ReturnOrigin.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden(
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Return origin does not match the pending external authentication ticket."
                )
            );
        }

        if (
            redirectUriValidator is null
            || !await redirectUriValidator.IsAllowedAsync(normalizedOrigin, ct)
        )
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden("INVALID_RETURN_ORIGIN", "Return origin is not allowed.")
            );
        }

        var ownershipError = await ValidateTenantOriginOwnershipAsync(
            uri,
            principalTenantId,
            principalTenantCode,
            tenantDomainRepository,
            ct,
            tenancySettings
        );
        if (ownershipError is not null)
            return Result.Failure<ValidatedHandoffOrigin?>(ownershipError);

        var sanitizedPath = ReturnPathSanitizer.Sanitize(requestedReturnPath, "/");
        return Result.Success<ValidatedHandoffOrigin?>(
            new ValidatedHandoffOrigin(normalizedOrigin, sanitizedPath)
        );
    }

    /// <summary>
    /// Verifies that a custom <c>TenantDomain</c> or tenant workspace subdomain belongs to the
    /// authenticated principal's tenant. Fails closed for platform admins or missing tenant codes on
    /// tenant <c>.admin.</c> subdomains to prevent cross-tenant session planting.
    /// </summary>
    public static async Task<Error?> ValidateTenantOriginOwnershipAsync(
        Uri originUri,
        Guid? principalTenantId,
        string? principalTenantCode,
        ITenantDomainRepository? tenantDomainRepository,
        CancellationToken ct,
        Core.Application.Settings.TenancySettings? tenancySettings = null
    )
    {
        var host = originUri.Host.ToLowerInvariant();
        if (
            host.StartsWith("api.", StringComparison.OrdinalIgnoreCase)
            || host.StartsWith("identity.", StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Forbidden(
                "INVALID_RETURN_ORIGIN",
                "Return origin cannot target a platform API or identity host."
            );
        }

        if (tenantDomainRepository is not null)
        {
            var domain = await tenantDomainRepository.GetActiveVerifiedByDomainAsync(host, ct);
            if (domain is not null)
            {
                var isDomainHealthy =
                    domain.IsVerified
                    && domain.IsActive
                    && !domain.IsDeleted
                    && domain.Tenant is { IsActive: true, IsDeleted: false, IsSuspended: false };
                if (!isDomainHealthy)
                {
                    return Error.Forbidden(
                        "INVALID_RETURN_ORIGIN",
                        "Return origin custom domain is not active or verified."
                    );
                }

                if (!principalTenantId.HasValue || domain.TenantId != principalTenantId.Value)
                {
                    return Error.Forbidden(
                        "CROSS_TENANT_ORIGIN_FORBIDDEN",
                        "Return origin does not belong to the authenticated tenant."
                    );
                }

                return null;
            }
        }

        // Guard `{tenantCode}.admin.{rootDomain}` workspace subdomains fail-closed for mismatched
        // tenants, platform admins (null tenantId), lookalike domains (e.g. `ahly.admin.evil.com`),
        // and principals without a resolved tenant code.
        var platformDomain = tenancySettings?.PlatformDomain ?? "admin.scripe.org";
        if (
            AuthOriginValidation.TryExtractWorkspaceSubdomainTenant(
                host,
                platformDomain,
                out var hostTenantCode
            )
        )
        {
            if (
                !principalTenantId.HasValue
                || string.IsNullOrWhiteSpace(principalTenantCode)
                || !string.Equals(
                    hostTenantCode,
                    principalTenantCode.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Forbidden(
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Return origin workspace does not match the authenticated tenant."
                );
            }
        }
        else if (host.Contains(".admin.", StringComparison.Ordinal))
        {
            return Error.Forbidden(
                "CROSS_TENANT_ORIGIN_FORBIDDEN",
                "Return origin workspace domain does not match the configured platform domain."
            );
        }

        return null;
    }

    /// <summary>
    /// Mints a single-use SHA-256 <see cref="ExternalAuthHandoffTicket"/> carrying the completed
    /// post-MFA session back to the verified <paramref name="origin"/>.
    /// </summary>
    public static Task<IssuedHandoffHandle> CreatePostMfaHandoffAsync(
        IExternalAuthHandoffStore handoffStore,
        ValidatedHandoffOrigin origin,
        HandoffSessionPayload session,
        CancellationToken ct
    ) =>
        handoffStore.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = string.IsNullOrWhiteSpace(session.Protocol) ? "oidc" : session.Protocol,
                Purpose = ExternalAuthPurposes.Login,
                ReturnOrigin = origin.Origin,
                ReturnPath = origin.ReturnPath,
                TargetTenantId = session.TenantId,
                TargetTenantCode = session.TenantCode,
                StaySignedIn = session.StaySignedIn,
                PrincipalType = session.PrincipalType,
                Email = session.Email,
                RequiresWorkspaceSelection = false,
                Requires2FA = false,
                AccessToken = session.AccessToken,
                RefreshToken = session.RefreshToken,
                ExpiresAt = session.ExpiresAt,
                SubscriptionStatus = session.SubscriptionStatus,
                GracePhase = session.GracePhase,
                EditionName = session.EditionName,
                MustChangePassword = session.MustChangePassword,
                RequireMfaEnrollment = session.RequireMfaEnrollment,
                BrowserBindingHash = session.BrowserBindingHash,
            },
            ct
        );
}
