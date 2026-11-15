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

        // ── Compute default post-login redirect path ───────────────────────────
        // Super admins and platform admins (no TenantId) always go to the main dashboard.
        // Tenant admins go to /hub ONLY if they have NO access to any Admin-type workspace
        // (i.e., all their workspaces are module workspaces like CRM, HRMS).
        var defaultRedirectPath = "/";
        if (admin.TenantId.HasValue && !tokenData.IsSystemProtectedAdmin)
        {
            var allWorkspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
            var adminTypeWorkspaces = allWorkspaces
                .Where(w => w.Type == WorkspaceType.Admin)
                .ToList();

            if (adminTypeWorkspaces.Count > 0)
            {
                var adminPermissions = tokenData.Permissions.ToHashSet(
                    StringComparer.OrdinalIgnoreCase
                );
                var roleIds = adminWithRoles.AdminRoles.Select(r => r.RoleId).ToList();
                var roleMenuItems =
                    roleIds.Count > 0
                        ? await _roleMenuItemRepository.GetByRoleIdsAsync(roleIds, ct)
                        : [];
                var explicitlyVisible = roleMenuItems
                    .Where(rm => rm.IsVisible)
                    .Select(rm => rm.MenuItemId)
                    .ToHashSet();
                var explicitlyHidden = roleMenuItems
                    .Where(rm => !rm.IsVisible)
                    .Select(rm => rm.MenuItemId)
                    .ToHashSet();
                explicitlyHidden.ExceptWith(explicitlyVisible);

                var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);
                var hasAdminWorkspaceAccess = adminTypeWorkspaces.Any(ws =>
                {
                    var wsItems = allMenuItems.Where(m =>
                        m.WorkspaceId == ws.Id || m.WorkspaceId is null
                    );
                    return wsItems.Any(m =>
                    {
                        if (explicitlyHidden.Contains(m.Id))
                            return false;
                        if (explicitlyVisible.Contains(m.Id))
                            return true;
                        if (
                            !string.IsNullOrEmpty(m.Resource)
                            && !adminPermissions.Contains($"{m.Resource}.view")
                        )
                            return false;
                        return true;
                    });
                });

                if (!hasAdminWorkspaceAccess)
                    defaultRedirectPath = "/hub";
            }
        }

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

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            StaySignedIn: request.StaySignedIn,
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile,
            DefaultRedirectPath: defaultRedirectPath
        );
    }


    // ─────────────────────────────────────────────────────────────────────────
    // EmailSenderRole.Auth documents "account lockout alerts" as part of its role —
    // this is that alert. Best-effort: a failed send must never fail the login
    // response the caller is waiting on, so errors are caught and logged, not thrown.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task SendLockoutAlertAsync(AdminEntity admin, CancellationToken ct)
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
                                + $"It will unlock automatically in {_securityOptions.LockoutMinutes} minutes, at {admin.LockoutEnd:f} UTC."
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
