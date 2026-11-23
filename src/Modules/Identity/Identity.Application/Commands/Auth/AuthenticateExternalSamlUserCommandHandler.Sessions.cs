using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Admin and user session completion helpers for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<Result<SamlAuthResult>> AuthenticateAdminAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid adminId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        // A tenant-registered IdP must never sign in an account belonging to another tenant.
        if (provider.TenantId.HasValue && !needsLink)
        {
            var tenantCheck = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
            if (tenantCheck is not null && tenantCheck.TenantId != provider.TenantId)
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
        var outcome = await _adminSessionService.CompleteLoginAsync(
            adminId,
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
                NewExternalLogin(provider, request, email, adminId: adminId, userId: null),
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

        var session = outcome.Value;
        return new SamlAuthResult(
            AccessToken: session.AccessToken,
            RefreshToken: session.RefreshToken,
            Type: "admin",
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
            TargetTenantId: request.TargetTenantId,
            TargetTenantCode: request.TargetTenantCode
        );
    }

    private async Task<Result<SamlAuthResult>> AuthenticateUserAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid userId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        var user = await _userRepository.GetByIdTrackedWithTenantAsync(userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (provider.TenantId.HasValue && user.TenantId != provider.TenantId.Value)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        if (user.Tenant is null || !user.Tenant.IsActive || user.Tenant.IsDeleted)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        if (user.Tenant is { IsSuspended: true })
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                )
            );
        }

        var now = DateTime.UtcNow;
        if (needsLink)
        {
            await _externalLoginRepository.AddAsync(
                NewExternalLogin(provider, request, email, adminId: null, userId: user.Id),
                ct
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
                    StaySignedIn: request.StaySignedIn,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TrustIdpMfa: provider.TrustIdpMfa,
                    MfaSatisfied: request.MfaSatisfied,
                    TwoFactorSource: TwoFactorSource,
                    CheckPasswordExpiry: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<SamlAuthResult>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            if (tokens.Requires2FA)
            {
                if (needsLink)
                    await _unitOfWork.SaveChangesAsync(ct);
                else if (matchedLogin is not null)
                    await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

                return new SamlAuthResult(
                    AccessToken: string.Empty,
                    RefreshToken: string.Empty,
                    Type: "user",
                    SubscriptionStatus: null,
                    GracePhase: null,
                    EditionName: null,
                    Requires2FA: true,
                    TwoFactorPendingToken: tokens.TwoFactorPendingToken,
                    ExpiresAt: DateTime.MinValue,
                    StaySignedIn: request.StaySignedIn,
                    Email: email,
                    ProviderName: provider.Name,
                    ProviderKey: request.Subject,
                    IdentityProviderId: provider.Id.ToString("D"),
                    ReturnOrigin: request.ReturnOrigin,
                    ReturnPath: request.ReturnPath,
                    TargetTenantId: user.TenantId,
                    TargetTenantCode: user.Tenant?.Code ?? request.TargetTenantCode
                );
            }

            if (!needsLink && matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            await TryLogSamlUserAttemptAsync(user.Username, true, $"SAML ({provider.Name})");

            return new SamlAuthResult(
                AccessToken: tokens.AccessToken ?? string.Empty,
                RefreshToken: tokens.RefreshToken ?? string.Empty,
                Type: "user",
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null,
                ExpiresAt: tokens.ExpiresAt,
                MustChangePassword: tokens.MustChangePassword,
                StaySignedIn: tokens.StaySignedIn,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment,
                Email: email,
                ProviderName: provider.Name,
                ProviderKey: request.Subject,
                IdentityProviderId: provider.Id.ToString("D"),
                ReturnOrigin: request.ReturnOrigin,
                ReturnPath: request.ReturnPath,
                TargetTenantId: user.TenantId,
                TargetTenantCode: user.Tenant?.Code ?? request.TargetTenantCode
            );
        }

        if (user.IsTwoFactorEnabled && !(provider.TrustIdpMfa || request.MfaSatisfied))
        {
            if (needsLink)
                await _unitOfWork.SaveChangesAsync(ct);
            else if (matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            var pendingToken = await _twoFactorTickets.IssueForUserAsync(
                user.Id,
                TwoFactorSource,
                staySignedIn: request.StaySignedIn,
                ct
            );
            return new SamlAuthResult(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                Type: "user",
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken,
                ExpiresAt: DateTime.MinValue,
                StaySignedIn: request.StaySignedIn
            );
        }

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7),
                AbsoluteExpiresAt = now.AddDays(7),
                IpAddress = request.IpAddress,
            },
            ct
        );

        user.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);

        if (!needsLink && matchedLogin is not null)
            await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

        await TryLogSamlUserAttemptAsync(user.Username, true, $"SAML ({provider.Name})");

        return new SamlAuthResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            Type: "user",
            SubscriptionStatus: null,
            GracePhase: null,
            EditionName: null,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            StaySignedIn: request.StaySignedIn
        );
    }

    private async Task TryLogSamlUserAttemptAsync(string identifier, bool success, string reason)
    {
        if (_auditService is null)
            return;
        try
        {
            await _auditService.LogLoginAttemptAsync(identifier, success, false, reason, CancellationToken.None);
        }
        catch { }
    }
}
