using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using DomainUser = global::Identity.Domain.Entities.User;
using TenantEntity = global::Identity.Domain.Entities.Tenant;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Tenant-scope, account-health, and security notification helpers for <see cref="Disable2FACommandHandler"/>.
/// </summary>
public sealed partial class Disable2FACommandHandler
{
    private bool HasSelfTenantAccess(DomainUser user, DomainUser userWithRoles)
    {
        if (_currentUser?.TenantId is not { } currentTenantId || currentTenantId == Guid.Empty)
            return true;

        if (user.TenantId.HasValue)
            return user.TenantId.Value == currentTenantId;

        return userWithRoles.UserRoles.Any(ar =>
            !ar.TenantId.HasValue || ar.TenantId == currentTenantId
        );
    }

    private Error? ValidateUserAndTenantHealth(DomainUser user, TenantEntity? rolesTenant)
    {
        if (!user.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        if (!user.IsAccountActivated)
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );

        var tenant = user.Tenant ?? rolesTenant;
        if (tenant is { IsActive: false } or { IsDeleted: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        if (tenant is { IsSuspended: true })
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        return null;
    }

    private async Task NotifyDisablementAsync(Guid userId, Guid? tenantId, CancellationToken ct)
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
                userId: userId,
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
                "Post-commit 2FA disablement notification failed for user {UserId}.",
                userId
            );
        }
    }
}
