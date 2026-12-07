using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

public sealed partial class SessionIssuerService
{
    /// <inheritdoc />
    public async Task<Result<SessionIssueResult>> IssueUserSessionAsync(
        UserSessionIssueRequest request,
        CancellationToken ct = default
    )
    {
        var user = request.User;

        if (
            request.EnforceMfaChallenge
            && user.IsTwoFactorEnabled
            && !(request.TrustIdpMfa || request.MfaSatisfied)
        )
        {
            var pendingToken = await _twoFactorTickets.IssueForUserAsync(
                user.Id,
                request.TwoFactorSource,
                request.StaySignedIn,
                ct
            );
            return new SessionIssueResult(
                Tokens: TokenResponse.TwoFactorChallenge(pendingToken, request.StaySignedIn),
                IssuedRefreshToken: null,
                AdminTokenData: null,
                UsedPendingTicketChallenge: true
            );
        }

        using var rlsScope = BeginPreAuthScope("SessionIssuerService.IssueUserSessionAsync");
        var policyTenantId = user.TenantId != Guid.Empty ? user.TenantId : (Guid?)null;
        var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
        var issuedAtOffset = request.IssuedAtUtc ?? DateTimeOffset.UtcNow;
        var now = issuedAtOffset.UtcDateTime;

        var effectiveStaySignedIn = request.ReplaceRefreshToken?.StaySignedIn
            ?? request.StaySignedIn;
        var refreshWindowResult = ResolveRefreshWindow(
            policy.Session,
            effectiveStaySignedIn,
            isImpersonation: false,
            request.ReplaceRefreshToken,
            now,
            request.AbsoluteExpiresAtOverride
        );
        if (refreshWindowResult.IsFailure)
        {
            return Result.Failure<SessionIssueResult>(refreshWindowResult.Error);
        }

        var (refreshExpiresAt, absoluteExpiresAt) = refreshWindowResult.Value;
        var mustChangePassword = request.ForceMustChangePasswordFalse
            ? false
            : user.MustChangePassword;
        var passwordNewlyExpired = false;

        if (
            !mustChangePassword
            && request.CheckPasswordExpiry
            && policy.Password.ExpiryDays is > 0
            && user.PasswordLastChanged.HasValue
            && now > user.PasswordLastChanged.Value.AddDays(policy.Password.ExpiryDays.Value)
        )
        {
            mustChangePassword = true;
            passwordNewlyExpired = true;
            user.MustChangePassword = true;
        }

        // Strict ordering: MustChangePassword completes before RequireMfaEnrollment wall activates.
        var requireMfaEnrollment =
            !mustChangePassword && !user.IsTwoFactorEnabled && policy.Mfa.Require2FA;

        var accessMinutes = ResolveAccessTokenMinutes(policy.Session);
        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            user.TenantId,
            mustChangePassword,
            requireMfaEnrollment,
            issuedAtOffset,
            accessMinutes
        );
        var accessExpiresAt = ResolveAccessTokenExpiresAtUtc(issuedAtOffset, accessMinutes);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = user.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
            AbsoluteExpiresAt = absoluteExpiresAt,
            StaySignedIn = effectiveStaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        if (request.RecordLoginActivity)
        {
            user.LastLoginAt = now;
            user.ResetFailedAttempts();
        }

        var persistResult = await PersistSessionMutationsAsync(
            request.ReplaceRefreshToken,
            request.ReplaceReason,
            newRefreshToken,
            syncTrackedPrincipalState: (request.RecordLoginActivity || passwordNewlyExpired)
                ? async txCt =>
                {
                    var tracked = await _userRepository.GetByIdTrackedWithTenantAsync(
                        user.Id,
                        txCt
                    );
                    if (tracked is not null)
                    {
                        if (request.RecordLoginActivity)
                        {
                            tracked.LastLoginAt = now;
                            tracked.ResetFailedAttempts();
                        }

                        if (passwordNewlyExpired)
                        {
                            tracked.MustChangePassword = true;
                        }
                    }
                }
                : null,
            pruneConcurrentAsync: txCt =>
                PruneConcurrentUserSessionsAsync(
                    user.Id,
                    policy.Session,
                    request.ReplaceRefreshToken is not null,
                    request.EnforceConcurrentSessionLimit,
                    request.IpAddress,
                    accessMinutes,
                    txCt
                ),
            commitUnitOfWork: request.CommitUnitOfWork,
            ct: ct
        );
        if (persistResult.IsFailure)
        {
            return Result.Failure<SessionIssueResult>(persistResult.Error);
        }

        await SessionJtiBindingHelper.TryBindAsync(
            _accountRevocationCache,
            newRefreshToken.Id,
            accessToken,
            TimeSpan.FromMinutes(accessMinutes),
            ct
        );

        if (passwordNewlyExpired)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasswordExpired,
                $"Password expired for user '{user.Username}' — forcing change",
                ct
            );
        }

        var (subscriptionStatus, gracePhase, editionName) = await ResolveSubscriptionMetadataAsync(
            policyTenantId,
            ct
        );

        _logger.LogDebug(
            "Issued user session for {UserId} (Mcp={Mcp}, MfaEnroll={MfaEnroll}, StaySignedIn={Stay})",
            user.Id,
            mustChangePassword,
            requireMfaEnrollment,
            effectiveStaySignedIn
        );

        var response = new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: accessExpiresAt,
            Requires2FA: false,
            StaySignedIn: effectiveStaySignedIn,
            MustChangePassword: mustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            RequireMfaEnrollment: requireMfaEnrollment
        );

        return new SessionIssueResult(
            Tokens: response,
            IssuedRefreshToken: newRefreshToken,
            AdminTokenData: null,
            UsedPendingTicketChallenge: false
        );
    }
}
