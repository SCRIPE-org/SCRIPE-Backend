using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using AdminEntity = global::Identity.Domain.Entities.Admin;
using TenantEntity = global::Identity.Domain.Entities.Tenant;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Tenant-scope, account-health, and security notification helpers for <see cref="Disable2FACommandHandler"/>.
/// </summary>
public sealed partial class Disable2FACommandHandler
{
    private bool HasSelfTenantAccess(AdminEntity admin, AdminEntity adminWithRoles)
    {
        if (_currentUser?.TenantId is not { } currentTenantId || currentTenantId == Guid.Empty)
            return true;

        if (admin.TenantId.HasValue)
            return admin.TenantId.Value == currentTenantId;

        return adminWithRoles.AdminRoles.Any(ar =>
            !ar.TenantId.HasValue || ar.TenantId == currentTenantId
        );
    }

    private Error? ValidateAdminAndTenantHealth(AdminEntity admin, TenantEntity? rolesTenant)
    {
        if (!admin.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        if (!admin.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );

        var tenant = admin.Tenant ?? rolesTenant;
        if (tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        if (tenant is { IsSuspended: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        return null;
    }

    private async Task NotifyDisablementAsync(Guid adminId, Guid? tenantId, CancellationToken ct)
    {
        if (_notificationService is null)
            return;
        try
        {
            await _notificationService.SendAsync(
                "Two-Factor Authentication (2FA) Disabled",
                "TOTP Multi-Factor Authentication was disabled on your enterprise account.",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: adminId,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                actionUrl: "/account/security",
                ct: ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(
                ex,
                "Post-commit 2FA disablement notification failed for admin {AdminId}.",
                adminId
            );
        }
    }
}
