using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using AdminEntity = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Post-MFA cross-origin handoff bridging and legacy fallback session issuance helpers for
/// <see cref="Verify2FACommandHandler"/>.
/// </summary>
public sealed partial class Verify2FACommandHandler
{
    private async Task<
        Result<PostMfaHandoffHelper.ValidatedHandoffOrigin?>
    > ValidateHandoffOriginAsync(
        Verify2FACommand request,
        bool isPendingPath,
        TwoFactorPendingTicket? ticket,
        AdminEntity admin,
        CancellationToken ct
    )
    {
        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateAdminLoginOriginAsync(
                request.RequestOrigin,
                admin.TenantId,
                admin.Tenant?.Code,
                ct
            );
            if (originError is not null)
                return originError;
        }

        return await PostMfaHandoffHelper.ValidateForPrincipalAsync(
            request.ReturnOrigin,
            request.ReturnPath,
            isPendingPath,
            admin.TenantId,
            admin.Tenant?.Code,
            _federationOptions?.Value,
            _handoffStore,
            _redirectUriValidator,
            _tenantDomainRepository,
            ct,
            ticket,
            _tenancySettings?.Value
        );
    }

    private async Task<Verify2FAResult> FinalizeVerify2FAResultAsync(
        Verify2FAResult directResult,
        AdminEntity admin,
        TwoFactorPendingTicket? ticket,
        PostMfaHandoffHelper.ValidatedHandoffOrigin? handoffOrigin,
        CancellationToken ct
    )
    {
        if (handoffOrigin is null || _handoffStore is null)
            return directResult;

        var handle = await PostMfaHandoffHelper.CreatePostMfaHandoffAsync(
            _handoffStore,
            handoffOrigin,
            new PostMfaHandoffHelper.HandoffSessionPayload(
                Protocol: ticket?.Source ?? "oidc",
                PrincipalType: AccountPrincipalTypes.User,
                TenantId: admin.TenantId,
                TenantCode: admin.Tenant?.Code,
                Email: admin.Email,
                AccessToken: directResult.AccessToken,
                RefreshToken: directResult.RefreshToken,
                ExpiresAt: directResult.ExpiresAt,
                StaySignedIn: directResult.StaySignedIn,
                MustChangePassword: directResult.MustChangePassword,
                RequireMfaEnrollment: directResult.RequireMfaEnrollment,
                SubscriptionStatus: directResult.SubscriptionStatus,
                GracePhase: directResult.GracePhase,
                EditionName: directResult.EditionName,
                BrowserBindingHash: ticket?.BrowserBindingHash
            ),
            ct
        );

        // Suppress direct access/refresh token emission on the central auth origin; the target
        // custom domain redeems `(HandoffCode, HandoffState)` via `/api/auth/session/establish`.
        return directResult with
        {
            AccessToken = string.Empty,
            RefreshToken = string.Empty,
            HandoffCode = handle.Code,
            HandoffState = handle.State,
            ReturnOrigin = handoffOrigin.Origin,
            ReturnPath = handoffOrigin.ReturnPath,
        };
    }

    private async Task<Result<Verify2FAResult>> IssueFallbackAdmin2FASessionAsync(
        AdminEntity admin,
        bool staySignedIn,
        TwoFactorPendingTicket? ticket,
        PostMfaHandoffHelper.ValidatedHandoffOrigin? handoffOrigin,
        CancellationToken ct
    )
    {
        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var now = DateTime.UtcNow;

        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = admin.Id,
                TenantId = admin.TenantId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = staySignedIn ? now.AddDays(7) : now.AddHours(24),
                AbsoluteExpiresAt = staySignedIn ? now.AddDays(30) : now.AddHours(24),
                StaySignedIn = staySignedIn,
            },
            ct
        );

        admin.LastLoginAt = now;
        admin.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);
        await _auditService.LogLoginAttemptAsync(admin.Username, true, true, null, ct);

        var userProfile = _mapper.Map<Identity.Application.DTOs.User.UserResponse>(adminWithRoles);

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo is not null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(
            new DateTimeOffset(now, TimeSpan.Zero)
        );
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = now.AddMinutes(minutes);
        }

        var fallbackResult = new Verify2FAResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: expiresAt,
            UserProfile: userProfile,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            StaySignedIn: staySignedIn
        );
        return await FinalizeVerify2FAResultAsync(fallbackResult, admin, ticket, handoffOrigin, ct);
    }
}
