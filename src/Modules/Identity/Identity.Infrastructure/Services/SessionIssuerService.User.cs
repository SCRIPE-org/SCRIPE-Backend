using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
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
            && HybridMfaPolicy.RequiresSecondFactor(
                user,
                request.TrustIdpMfa,
                request.MfaSatisfied
            )
        )
        {
            var pendingToken = await _twoFactorTickets.IssueAsync(
                user.Id,
                request.TwoFactorSource,
                request.StaySignedIn,
                ct
            );
            return new SessionIssueResult(
                Tokens: TokenResponse.TwoFactorChallenge(pendingToken, request.StaySignedIn),
                IssuedRefreshToken: null,
                UserTokenData: null,
                UsedPendingTicketChallenge: true
            );
        }

        using var rlsScope = BeginPreAuthScope("SessionIssuerService.IssueUserSessionAsync");
        var userWithRoles =
            request.PreloadedUserWithRoles
            ?? await _userRepository.GetWithRolesAsync(user.Id, ct);
        if (userWithRoles is null)
        {
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var tokenData = _userSecurityService.ExtractTokenData(userWithRoles);
        var policyTenantId =
            request.PolicyTenantIdOverride
            ?? user.TenantId
            ?? userWithRoles.UserRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
        var issuedAtOffset = request.IssuedAtUtc ?? DateTimeOffset.UtcNow;
        var now = issuedAtOffset.UtcDateTime;

        var effectiveStaySignedIn = request.ImpersonatorUserId.HasValue
            ? false
            : (request.ReplaceRefreshToken?.StaySignedIn ?? request.StaySignedIn);

        var refreshWindowResult = ResolveRefreshWindow(
            policy.Session,
            effectiveStaySignedIn,
            request.ImpersonatorUserId.HasValue,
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
            && !request.ImpersonatorUserId.HasValue
            && policy.Password.ExpiryDays is > 0
            && user.PasswordLastChanged.HasValue
            && now > user.PasswordLastChanged.Value.AddDays(policy.Password.ExpiryDays.Value)
        )
        {
            mustChangePassword = true;
            passwordNewlyExpired = true;
            userWithRoles.MustChangePassword = true;
        }

        // Strict ordering: MustChangePassword completes before RequireMfaEnrollment wall activates.
        var requireMfaEnrollment = false;
        if (
            !request.ImpersonatorUserId.HasValue
            && !mustChangePassword
            && !user.IsTwoFactorEnabled
            && (policy.Mfa.Require2FA || user.RequireMfaReEnrollment)
        )
        {
            var hasPasskey = (await _userPasskeyRepository.GetByUserIdAsync(user.Id, ct)).Any(
                p => !p.IsDeleted
            );
            requireMfaEnrollment = !hasPasskey || user.RequireMfaReEnrollment;
        }

        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );
        _permissionCache.PrimeRecordScopesAndGrants(
            user.Id,
            tokenData.PermissionRecordScopes,
            tokenData.BoundGrants,
            user.NearestDelegationBoundaryUtc
        );

        var accessMinutes = ResolveAccessTokenMinutes(policy.Session);
        var accessToken = _jwtService.GenerateUserToken(
            user.Id,
            user.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            mustChangePassword,
            request.ImpersonatorUserId,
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
            ImpersonatorUserId = request.ImpersonatorUserId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
            AbsoluteExpiresAt = absoluteExpiresAt,
            StaySignedIn = effectiveStaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        if (request.RecordLoginActivity)
            userWithRoles.LastLoginAt = now;

        var persistResult = await PersistSessionMutationsAsync(
            request.ReplaceRefreshToken,
            request.ReplaceReason,
            newRefreshToken,
            syncTrackedPrincipalState: (request.RecordLoginActivity || passwordNewlyExpired)
                ? async txCt =>
                {
                    await _userRepository.RecordSuccessfulSessionAsync(
                        user.Id,
                        now,
                        request.RecordLoginActivity,
                        passwordNewlyExpired,
                        txCt
                    );
                }
                : null,
            pruneConcurrentAsync: txCt =>
                PruneConcurrentUserSessionsAsync(
                    user.Id,
                    policy.Session,
                    request.ImpersonatorUserId.HasValue,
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
            tokenData.TenantId ?? policyTenantId,
            ct
        );

        userWithRoles.MustChangePassword = mustChangePassword;
        var userProfile = _mapper.Map<UserResponse>(userWithRoles);
        if (userProfile is not null)
        {
            var expiryDays = policy.Password.ExpiryDays;
            if (expiryDays is > 0 && userWithRoles.PasswordLastChanged.HasValue)
            {
                var elapsedDays = (now - userWithRoles.PasswordLastChanged.Value).TotalDays;
                userProfile = userProfile with
                {
                    IsPasswordExpired = elapsedDays > expiryDays.Value,
                    DaysUntilPasswordExpiry = Math.Max(0, expiryDays.Value - (int)elapsedDays),
                };
            }
            else
            {
                userProfile = userProfile with
                {
                    IsPasswordExpired = false,
                    DaysUntilPasswordExpiry = null,
                };
            }
        }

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
            UserProfile: userProfile,
            DefaultRedirectPath: request.DefaultRedirectPath,
            LastWorkspaceKey: request.LastWorkspaceKey,
            RequireMfaEnrollment: requireMfaEnrollment
        );

        return new SessionIssueResult(
            Tokens: response,
            IssuedRefreshToken: newRefreshToken,
            UserTokenData: tokenData,
            UsedPendingTicketChallenge: false
        );
    }
}
