using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// User session completion for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<Result<SamlAuthResult>> AuthenticateUserAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid userId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct,
        Identity.Domain.Entities.User? preloadedUser = null
    )
    {
        var resolvedUser =
            preloadedUser ?? await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);

        // A tenant-registered IdP must never sign in an account belonging to another tenant.
        if (provider.TenantId.HasValue && !needsLink)
        {
            if (resolvedUser is not null && resolvedUser.TenantId != provider.TenantId)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(
                        ErrorCodes.InvalidCredentials,
                        _l["sso.invalidExternalLogin"]
                    )
                );
            }
        }

        // Shared service enforces active/deleted/suspended/LockoutEnd, HybridMfaPolicy, JWT/refresh and UpdateLastLoginAtAsync.
        var outcome = await _userSessionService.CompleteLoginAsync(
            userId,
            source: TwoFactorSource,
            trustIdpMfa: provider.TrustIdpMfa,
            mfaSatisfied: request.MfaSatisfied,
            staySignedIn: request.StaySignedIn,
            ipAddress: request.IpAddress,
            ct: ct
        );
        if (!outcome.IsSuccess)
            return Result.Failure<SamlAuthResult>(outcome.Error);

        if (needsLink)
        {
            await _externalLoginRepository.AddAsync(
                NewExternalLogin(provider, request, email, userId: userId, customerAccountId: null),
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);
        }
        else if (matchedLogin is not null)
        {
            await _externalLoginRepository.MarkUsedAsync(
                matchedLogin.Id,
                provider.Id,
                DateTime.UtcNow,
                ct
            );
        }

        var effectiveTenantId = resolvedUser is not null
            ? resolvedUser.TenantId
            : (provider.TenantId ?? request.TargetTenantId);
        var effectiveTenantCode = resolvedUser is not null
            ? (
                await ExternalProviderTenantPolicy.ResolveTenantCodeAsync(
                    resolvedUser.TenantId,
                    resolvedUser.Tenant,
                    _tenantRepository,
                    ct
                )
                ?? (
                    resolvedUser.TenantId == request.TargetTenantId
                        ? request.TargetTenantCode
                        : null
                )
            )
            : (
                !provider.TenantId.HasValue || provider.TenantId == request.TargetTenantId
                    ? request.TargetTenantCode
                    : null
            );

        var session = outcome.Value;
        return new SamlAuthResult(
            AccessToken: session.AccessToken,
            RefreshToken: session.RefreshToken,
            Type: AccountPrincipalTypes.User,
            SubscriptionStatus: session.SubscriptionStatus,
            GracePhase: session.GracePhase,
            EditionName: session.EditionName,
            Requires2FA: session.Requires2FA,
            TwoFactorPendingToken: session.TwoFactorPendingToken,
            Linked: false,
            ExpiresAt: session.ExpiresAt,
            MustChangePassword: session.MustChangePassword,
            StaySignedIn: session.StaySignedIn,
            RequireMfaEnrollment: session.RequireMfaEnrollment,
            Email: email,
            ProviderName: provider.Name,
            ProviderKey: request.Subject,
            IdentityProviderId: provider.Id.ToString("D"),
            ReturnOrigin: request.ReturnOrigin,
            ReturnPath: request.ReturnPath,
            TargetTenantId: effectiveTenantId,
            TargetTenantCode: effectiveTenantCode
        );
    }
}
