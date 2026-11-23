using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared fail-closed origin validation, tenant-domain ownership enforcement, and post-MFA
/// <see cref="ExternalAuthHandoffTicket"/> minting used by <see cref="Verify2FACommandHandler"/>,
/// <see cref="VerifyUser2FACommandHandler"/>, and <see cref="CompleteOidcWorkspaceSelectionCommandHandler"/>.
/// </summary>
internal static class PostMfaHandoffHelper
{
    internal sealed record ValidatedHandoffOrigin(string Origin, string ReturnPath);

    internal sealed record HandoffSessionPayload(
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
        string? EditionName = null
    );

    /// <summary>
    /// Validates an optional cross-origin <paramref name="requestedReturnOrigin"/> against
    /// <see cref="IExternalRedirectUriValidator"/> and enforces tenant-domain / tenant-workspace
    /// isolation so a verified session can never be handed off to another tenant's origin.
    /// </summary>
    internal static async Task<Result<ValidatedHandoffOrigin?>> ValidateForPrincipalAsync(
        string? requestedReturnOrigin,
        string? requestedReturnPath,
        bool isPendingPath,
        Guid? principalTenantId,
        string? principalTenantCode,
        CentralFederationOptions? federationOptions,
        IExternalAuthHandoffStore? handoffStore,
        IExternalRedirectUriValidator? redirectUriValidator,
        ITenantDomainRepository? tenantDomainRepository,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(requestedReturnOrigin))
            return Result.Success<ValidatedHandoffOrigin?>(null);

        if (!isPendingPath)
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden(
                    "HANDOFF_REQUIRES_PENDING_TICKET",
                    "Cross-origin post-MFA handoff requires a pending external authentication ticket."
                )
            );
        }

        if (federationOptions?.IsUnifiedHandoffActive != true || handoffStore is null)
            return Result.Success<ValidatedHandoffOrigin?>(null);

        var trimmed = requestedReturnOrigin.Trim();
        if (
            trimmed.Length > 2000
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        )
        {
            return Result.Failure<ValidatedHandoffOrigin?>(
                Error.Forbidden("INVALID_RETURN_ORIGIN", "Return origin is not valid.")
            );
        }

        var normalizedOrigin = uri.GetLeftPart(UriPartial.Authority);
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
            ct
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
    /// authenticated principal's tenant. Prevents cross-tenant session planting.
    /// </summary>
    internal static async Task<Error?> ValidateTenantOriginOwnershipAsync(
        Uri originUri,
        Guid? principalTenantId,
        string? principalTenantCode,
        ITenantDomainRepository? tenantDomainRepository,
        CancellationToken ct
    )
    {
        var host = originUri.Host.ToLowerInvariant();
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

        // Guard `{tenantCode}.admin.{rootDomain}` workspace subdomains against cross-tenant mismatch.
        var adminMarkerIndex = host.IndexOf(".admin.", StringComparison.Ordinal);
        if (adminMarkerIndex > 0)
        {
            var hostTenantCode = host[..adminMarkerIndex];
            if (
                principalTenantId.HasValue
                && !string.IsNullOrWhiteSpace(principalTenantCode)
                && !string.Equals(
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

        return null;
    }

    /// <summary>
    /// Mints a single-use SHA-256 <see cref="ExternalAuthHandoffTicket"/> carrying the completed
    /// post-MFA session back to the verified <paramref name="origin"/>.
    /// </summary>
    internal static Task<IssuedHandoffHandle> CreatePostMfaHandoffAsync(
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
            },
            ct
        );
}
