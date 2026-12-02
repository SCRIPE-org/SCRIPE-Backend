using System.Diagnostics;
using System.Linq;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="AdminLoginCommandHandler"/>.
/// </summary>
public sealed partial class AdminLoginCommandHandler
{
    /// <summary>
    /// Audits the login, enriches subscription metadata, resolves the default redirect path,
    /// and constructs the final <see cref="TokenResponse"/>.
    /// </summary>
    private async Task<Result<TokenResponse>> BuildAuthenticatedTokenResponseAsync(
        AdminEntity admin,
        AdminEntity adminWithRoles,
        TokenGenerationModel tokenData,
        AdminLoginCommand request,
        string accessToken,
        string refreshTokenValue,
        long dbQueryMs,
        long pwdHashMs,
        long tokenGenMs,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        // Fire-and-forget: don't block login response for audit write.
        // Use a continuation to capture any exceptions rather than silently discarding them.
        _ = _auditService
            .LogLoginAttemptAsync(request.Identifier, true, true, null, CancellationToken.None)
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for login: {Identifier}",
                        request.Identifier
                    ),
                TaskContinuationOptions.OnlyOnFaulted
            );

        // Enrich login response with subscription status for tenant admins
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        // Keep DefaultRedirectPath uniform across all interactive Admin auth channels;
        // actual 6-tier post-login landing is resolved cleanly by GET /api/v1/menus/navigation.
        const string defaultRedirectPath = "/";

        totalSw.Stop();
        if (totalSw.ElapsedMilliseconds > 2000)
        {
            _logger.LogWarning(
                "Admin login took abnormally long: {TotalMs}ms (DB: {DbMs}ms, Pwd: {PwdMs}ms, Token: {TokenMs}ms) for identifier {Identifier}",
                totalSw.ElapsedMilliseconds,
                dbQueryMs,
                pwdHashMs,
                tokenGenMs,
                request.Identifier
            );
        }

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc();
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = DateTime.UtcNow.AddMinutes(minutes);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: expiresAt,
            StaySignedIn: request.StaySignedIn,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile,
            DefaultRedirectPath: defaultRedirectPath
        );
    }

    private async Task<(int MaxFailedAttempts, int LockoutMinutes)> ResolveEffectiveLockoutAsync(
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (_securityPolicyService is not null)
        {
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            return (
                policy.Lockout.MaxAttempts > 0
                    ? policy.Lockout.MaxAttempts
                    : Math.Max(1, _securityOptions.MaxFailedAttempts),
                policy.Lockout.LockoutMinutes > 0
                    ? policy.Lockout.LockoutMinutes
                    : Math.Max(1, _securityOptions.LockoutMinutes)
            );
        }

        return (
            Math.Max(1, _securityOptions.MaxFailedAttempts),
            Math.Max(1, _securityOptions.LockoutMinutes)
        );
    }

    // ─────────────────────────────────────────────────────────────────────────
    // EmailSenderRole.Auth documents "account lockout alerts" as part of its role —
    // this is that alert. Best-effort: a failed send must never fail the login
    // response the caller is waiting on, so errors are caught and logged, not thrown.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task SendLockoutAlertAsync(
        AdminEntity admin,
        int lockoutMinutes,
        CancellationToken ct
    )
    {
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    admin.Email,
                    "SecurityAlert",
                    new Dictionary<string, string>
                    {
                        { "UserName", admin.FirstName ?? admin.Username },
                        {
                            "AlertReason",
                            $"Your account was temporarily locked after several failed sign-in attempts. "
                                + $"It will unlock automatically in {lockoutMinutes} minutes, at {admin.LockoutEnd:f} UTC."
                        },
                    },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send lockout security alert email for admin {AdminId}",
                admin.Id
            );
        }
    }
}
