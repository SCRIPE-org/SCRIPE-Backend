using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Colleague-targeted, least-privilege bounded delegation workflow for
/// <see cref="CreateAccountGovernanceActionCommandHandler"/>.
/// </summary>
public sealed partial class CreateAccountGovernanceActionCommandHandler
{
    private async Task<Result<AccountDelegationItemDto>> HandleDelegationAsync(
        AdminEntity caller,
        string grantorName,
        string delegationType,
        CreateAccountGovernanceActionRequest p,
        AccountScopePolicyHelper.CallerCapabilityContext capability,
        CancellationToken ct
    )
    {
        if (
            !capability.IsPlatformAdmin
            && caller.TenantId is Guid callerTenantId
            && callerTenantId != Guid.Empty
            && _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(
                callerTenantId,
                "Identity.VacationDelegation",
                ct
            )
        )
        {
            return Error.Forbidden(
                "Entitlements.FeatureDisabled",
                "Vacation delegation is disabled for the active tenant edition."
            );
        }

        var rawTarget = !string.IsNullOrWhiteSpace(p.TargetAdminId)
            ? p.TargetAdminId.Trim()
            : p.TargetDelegateEmailOrId?.Trim();

        if (string.IsNullOrWhiteSpace(rawTarget))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A target colleague identifier, email, or username is required."
            );
        }

        Guid? targetGuid = null;
        if (_idEncryption.TryDecrypt(rawTarget) is Guid decryptedId && decryptedId != Guid.Empty)
        {
            targetGuid = decryptedId;
        }
        else if (!string.IsNullOrWhiteSpace(p.TargetAdminId))
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                "Invalid target administrator identifier."
            );
        }

        if (targetGuid == caller.Id)
        {
            return Error.Validation(
                "Identity.SelfDelegationForbidden",
                "Administrators cannot delegate authority to themselves."
            );
        }

        var targetAdmin = await _sovereignRepository.ResolveDelegationTargetAsync(
            caller.TenantId,
            capability.IsPlatformAdmin,
            caller.Id,
            targetGuid,
            p.TargetDelegateEmailOrId,
            ct
        );

        if (targetAdmin is null)
        {
            return Error.NotFound(
                "Identity.ColleagueNotFound",
                "Target administrator colleague was not found within your active tenancy boundary."
            );
        }

        if (targetAdmin.Id == caller.Id)
        {
            return Error.Validation(
                "Identity.SelfDelegationForbidden",
                "Administrators cannot delegate authority to themselves."
            );
        }

        if (
            !AccountScopePolicyHelper.TryValidateRequestedPermissions(
                p.Permissions,
                capability,
                defaultToReadOnlyWhenNull: false,
                out var perms,
                out var permError
            )
        )
        {
            return permError!;
        }

        var now = DateTime.UtcNow;
        var starts = (p.StartsAtUtc ?? now).ToUniversalTime();
        var ends = (p.EndsAtUtc ?? starts.AddDays(7)).ToUniversalTime();

        if (ends <= starts || ends <= now)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Delegation expiration timestamp must be in the future and after the start timestamp."
            );
        }

        if ((ends - starts) > TimeSpan.FromDays(MaxDelegationDays))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Authority delegations cannot exceed {MaxDelegationDays} days."
            );
        }

        var delegateName = FormatDisplayName(targetAdmin);
        var justification = string.IsNullOrWhiteSpace(p.Justification)
            ? $"Scheduled {delegationType} Authority Delegation"
            : p.Justification.Trim();

        var delegation = new UserDelegation
        {
            Id = Guid.NewGuid(),
            PrincipalUserId = caller.Id,
            DelegateUserId = targetAdmin.Id,
            DelegateDisplayName = delegateName,
            TenantId = caller.TenantId,
            DelegationType = delegationType,
            GrantedScopesJson = JsonSerializer.Serialize(perms),
            StartsAtUtc = starts,
            ExpiresAtUtc = ends,
            Justification = Truncate(justification, 500),
        };

        await _sovereignRepository.AddDelegationAsync(delegation, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _permissionCache?.InvalidateAdmin(targetAdmin.Id);

        await _auditService.LogSecurityEventAsync(
            "Account.DelegationCreated",
            JsonSerializer.Serialize(
                new
                {
                    PrincipalAdminId = caller.Id,
                    DelegateAdminId = targetAdmin.Id,
                    DelegationId = delegation.Id,
                    delegation.DelegationType,
                    TenantId = caller.TenantId,
                    Scopes = perms,
                    StartsAtUtc = starts,
                    ExpiresAtUtc = ends,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Authority Delegation Granted",
                    $"{grantorName} delegated {perms.Count} permission scope(s) to {delegateName} until {ends:u}.",
                    NotificationType.Info,
                    NotificationTarget.User,
                    userId: targetAdmin.Id,
                    tenantId: caller.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/governance",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit delegation notification failed for target admin {TargetAdminId}.",
                    targetAdmin.Id
                );
            }
        }

        return new AccountDelegationItemDto(
            _idEncryption.Encrypt(delegation.Id),
            _idEncryption.Encrypt(caller.Id),
            grantorName,
            _idEncryption.Encrypt(targetAdmin.Id),
            delegateName,
            perms,
            starts,
            ends,
            "Active",
            delegation.Justification
        );
    }

    private async Task<HashSet<string>> BuildBreakGlassScopeCeilingAsync(
        AdminEntity caller,
        AccountScopePolicyHelper.CallerCapabilityContext capability,
        List<UserDelegation> custodyGrants,
        bool isTenantSuperAdmin,
        CancellationToken ct
    )
    {
        var ceiling = new HashSet<string>(
            capability.EffectivePermissions.Where(c => !capability.PlatformOnlyCodes.Contains(c)),
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var grant in custodyGrants)
        {
            foreach (
                var scope in AccountScopePolicyHelper.ParseStringListJson(grant.GrantedScopesJson)
            )
            {
                if (!capability.PlatformOnlyCodes.Contains(scope))
                    ceiling.Add(scope);
            }
        }

        // TenantSuperAdmins (and admins holding break-glass permission with repository catalog) may request
        // tenant-licensed non-PlatformOnly catalog permissions; non-super admins are restricted to custody + own effective perms.
        if (
            isTenantSuperAdmin
            && _permissionRepository is not null
            && caller.TenantId is Guid tid
            && tid != Guid.Empty
            && _tenantPermissionRepository is not null
        )
        {
            var ids = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(tid, ct);
            var licensedIds = ids is null ? new HashSet<Guid>() : [.. ids];

            var catalog = (await _permissionRepository.GetFilteredAsync(null, null, ct)) ?? [];
            foreach (var perm in catalog)
            {
                if (perm.PlatformOnly || perm.IsDeleted)
                    continue;
                if (!licensedIds.Contains(perm.Id))
                    continue;
                ceiling.Add(perm.PermissionCode);
            }
        }

        return ceiling;
    }
}
