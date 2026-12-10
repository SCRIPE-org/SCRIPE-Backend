using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

public sealed partial class SessionIssuerService
{
    /// <inheritdoc />
    public async Task<Result<SessionIssueResult>> IssueAdminSessionAsync(
        AdminSessionIssueRequest request,
        CancellationToken ct = default
    )
    {
        var admin = request.Admin;

        if (
            request.EnforceMfaChallenge
            && HybridMfaPolicy.RequiresSecondFactor(
                admin,
                request.TrustIdpMfa,
                request.MfaSatisfied
            )
        )
        {
            var pendingToken = await _twoFactorTickets.IssueAsync(
                admin.Id,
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

        using var rlsScope = BeginPreAuthScope("SessionIssuerService.IssueAdminSessionAsync");
        var adminWithRoles = request.PreloadedAdminWithRoles
            ?? await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
        {
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
        var policyTenantId = request.PolicyTenantIdOverride
            ?? admin.TenantId
            ?? adminWithRoles.AdminRoles.FirstOrDefault(ar => ar.TenantId.HasValue)?.TenantId;

        var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
        var issuedAtOffset = request.IssuedAtUtc ?? DateTimeOffset.UtcNow;
        var now = issuedAtOffset.UtcDateTime;

        var effectiveStaySignedIn = request.ImpersonatorAdminId.HasValue
            ? false
            : (request.ReplaceRefreshToken?.StaySignedIn ?? request.StaySignedIn);

        var refreshWindowResult = ResolveRefreshWindow(
            policy.Session,
            effectiveStaySignedIn,
            request.ImpersonatorAdminId.HasValue,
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
            : admin.MustChangePassword;
        var passwordNewlyExpired = false;

        if (
            !mustChangePassword
            && request.CheckPasswordExpiry
            && !request.ImpersonatorAdminId.HasValue
            && policy.Password.ExpiryDays is > 0
            && admin.PasswordLastChanged.HasValue
            && now > admin.PasswordLastChanged.Value.AddDays(policy.Password.ExpiryDays.Value)
        )
        {
            mustChangePassword = true;
            passwordNewlyExpired = true;
            admin.MustChangePassword = true;
            adminWithRoles.MustChangePassword = true;
        }

        // Strict ordering: MustChangePassword completes before RequireMfaEnrollment wall activates.
        var requireMfaEnrollment = false;
        if (
            !request.ImpersonatorAdminId.HasValue
            && !mustChangePassword
            && !admin.IsTwoFactorEnabled
            && (policy.Mfa.Require2FA || admin.RequireMfaReEnrollment)
        )
        {
            var hasPasskey = (await _adminPasskeyRepository.GetByAdminIdAsync(admin.Id, ct)).Any(
                p => !p.IsDeleted
            );
            requireMfaEnrollment = !hasPasskey || admin.RequireMfaReEnrollment;
        }

        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );
        _permissionCache.PrimeRecordScopesAndGrants(
            admin.Id,
            tokenData.PermissionRecordScopes,
            tokenData.BoundGrants,
            admin.NearestDelegationBoundaryUtc
        );

        var accessMinutes = ResolveAccessTokenMinutes(policy.Session);
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            mustChangePassword,
            request.ImpersonatorAdminId,
            requireMfaEnrollment,
            issuedAtOffset,
            accessMinutes
        );
        var accessExpiresAt = ResolveAccessTokenExpiresAtUtc(issuedAtOffset, accessMinutes);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            TenantId = admin.TenantId,
            ImpersonatorAdminId = request.ImpersonatorAdminId,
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
            admin.LastLoginAt = now;
            admin.ResetFailedAttempts();
            adminWithRoles.LastLoginAt = now;
        }

        var persistResult = await PersistSessionMutationsAsync(
            request.ReplaceRefreshToken,
            request.ReplaceReason,
            newRefreshToken,
            syncTrackedPrincipalState: (request.RecordLoginActivity || passwordNewlyExpired)
                ? async txCt =>
                {
                    var tracked = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(
                        admin.Id,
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
                PruneConcurrentAdminSessionsAsync(
                    admin.Id,
                    policy.Session,
                    request.ImpersonatorAdminId.HasValue,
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
                $"Password expired for admin '{admin.Username}' — forcing change",
                ct
            );
        }

        var (subscriptionStatus, gracePhase, editionName) = await ResolveSubscriptionMetadataAsync(
            tokenData.TenantId ?? policyTenantId,
            ct
        );

        adminWithRoles.MustChangePassword = mustChangePassword;
        var userProfile = _mapper.Map<AdminResponse>(adminWithRoles);
        if (userProfile is not null)
        {
            var expiryDays = policy.Password.ExpiryDays;
            if (expiryDays is > 0 && adminWithRoles.PasswordLastChanged.HasValue)
            {
                var elapsedDays = (now - adminWithRoles.PasswordLastChanged.Value).TotalDays;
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
            "Issued admin session for {AdminId} (Mcp={Mcp}, MfaEnroll={MfaEnroll}, StaySignedIn={Stay})",
            admin.Id,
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
            AdminTokenData: tokenData,
            UsedPendingTicketChallenge: false
        );
    }
}
