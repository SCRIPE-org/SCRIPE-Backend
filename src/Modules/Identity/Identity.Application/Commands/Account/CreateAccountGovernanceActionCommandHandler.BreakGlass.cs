using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Policy-validated Break-Glass emergency authority activation workflow for
/// <see cref="CreateAccountGovernanceActionCommandHandler"/>.
/// </summary>
public sealed partial class CreateAccountGovernanceActionCommandHandler
{
    private async Task<Result<AccountDelegationItemDto>> HandleBreakGlassAsync(
        AdminEntity caller,
        string grantorName,
        CreateAccountGovernanceActionRequest p,
        AccountScopePolicyHelper.CallerCapabilityContext capability,
        CancellationToken ct
    )
    {
        if (capability.IsPlatformAdmin)
        {
            return Error.Forbidden(
                "Identity.BreakGlassNotApplicable",
                "Platform Sovereign administrators already hold standing platform authority and cannot trigger self-service Break-Glass elevation."
            );
        }

        if (!caller.IsAccountActivated || caller.MustChangePassword)
        {
            return Error.Forbidden(
                "Identity.BreakGlassIneligible",
                "Account must complete activation and password requirements before initiating Break-Glass elevation."
            );
        }

        var ticket = p.IncidentTicketId?.Trim();
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length < 4)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Break-Glass elevation requires a valid incident ticket reference (minimum 4 characters)."
            );
        }

        var rawJustification = p.Justification?.Trim();
        if (string.IsNullOrWhiteSpace(rawJustification) || rawJustification.Length < 10)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Break-Glass elevation requires a detailed incident justification (minimum 10 characters)."
            );
        }

        var now = DateTime.UtcNow;
        var existingDelegations = (
            await _sovereignRepository.GetDelegationsAsync(caller.Id, caller.TenantId, ct)
        ) ?? [];

        if (
            existingDelegations.Any(d =>
                string.Equals(d.DelegationType, "BreakGlass", StringComparison.OrdinalIgnoreCase)
                && d.PrincipalAdminId == caller.Id
                && !d.RevokedAtUtc.HasValue
                && d.ExpiresAtUtc > now
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                "An active Break-Glass elevation already exists for this administrator."
            );
        }

        var custodyGrants = existingDelegations
            .Where(d =>
                d.DelegateAdminId == caller.Id
                && d.PrincipalAdminId != caller.Id
                && (
                    string.Equals(
                        d.DelegationType,
                        "SuccessionCustody",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || string.Equals(
                        d.DelegationType,
                        "BreakGlassPolicy",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                && !d.RevokedAtUtc.HasValue
                && d.StartsAtUtc <= now
                && d.ExpiresAtUtc > now
            )
            .ToList();

        var hasBreakGlassPermission =
            capability.EffectivePermissions.Contains("identity.break_glass.request")
            || capability.EffectivePermissions.Contains("admins.break_glass")
            || capability.EffectivePermissions.Contains("account.break_glass");

        var isTenantSuperAdmin = caller.AdminRoles.Any(ar =>
            ar.IsActive
            && !ar.IsDeleted
            && ar.Role is not null
            && !ar.Role.IsDeleted
            && ar.Role.IsTenantSuperAdmin
        );

        if (custodyGrants.Count == 0 && !hasBreakGlassPermission && !isTenantSuperAdmin)
        {
            return Error.Forbidden(
                "Identity.BreakGlassIneligible",
                "Administrator does not hold a Break-Glass eligible role, permission, or active pre-approved Succession Custody policy."
            );
        }

        var starts = (p.StartsAtUtc ?? now).ToUniversalTime();
        var ends = (p.EndsAtUtc ?? starts.AddHours(2)).ToUniversalTime();

        if (ends <= starts || ends <= now)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Break-Glass expiration timestamp must be in the future and after the start timestamp."
            );
        }

        if ((ends - starts) > TimeSpan.FromHours(MaxBreakGlassHours))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Break-Glass emergency elevations cannot exceed {MaxBreakGlassHours} hours."
            );
        }

        var requested = (p.Permissions ?? [])
            .Select(static s => s?.Trim())
            .Where(static s => !string.IsNullOrWhiteSpace(s))
            .Select(static s => s!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requested.Count == 0)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Specify the minimum emergency permission scopes required for this Break-Glass elevation."
            );
        }

        if (requested.Count > MaxBreakGlassScopes)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Break-Glass elevation cannot exceed {MaxBreakGlassScopes} discrete permission scopes."
            );
        }

        var allowedCeiling = await BuildBreakGlassScopeCeilingAsync(
            caller,
            capability,
            custodyGrants,
            isTenantSuperAdmin,
            ct
        );

        foreach (var scope in requested)
        {
            if (scope == "*" || scope.EndsWith(".*", StringComparison.Ordinal))
            {
                return Error.Forbidden(
                    "Identity.BreakGlassScopeExceeded",
                    "Wildcard permissions are strictly forbidden in Break-Glass elevations."
                );
            }

            if (capability.PlatformOnlyCodes.Contains(scope))
            {
                return Error.Forbidden(
                    "Identity.PlatformScopeDenied",
                    $"Scope '{scope}' is restricted to Platform Sovereign Control Plane and cannot be elevated via tenant Break-Glass."
                );
            }

            if (!allowedCeiling.Contains(scope))
            {
                return Error.Forbidden(
                    "Identity.BreakGlassScopeExceeded",
                    $"Scope '{scope}' exceeds the configured Break-Glass policy ceiling for this account."
                );
            }
        }

        var combinedJustification = Truncate($"[Ticket: {ticket}] {rawJustification}", 500);
        var delegation = new AdminDelegation
        {
            Id = Guid.NewGuid(),
            PrincipalAdminId = caller.Id,
            DelegateAdminId = caller.Id,
            DelegateDisplayName = grantorName,
            TenantId = caller.TenantId,
            DelegationType = "BreakGlass",
            GrantedScopesJson = JsonSerializer.Serialize(requested),
            StartsAtUtc = starts,
            ExpiresAtUtc = ends,
            Justification = combinedJustification,
        };

        await _sovereignRepository.AddDelegationAsync(delegation, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _permissionCache?.InvalidateAdmin(caller.Id);

        await _auditService.LogSecurityEventAsync(
            "Account.BreakGlassElevated",
            JsonSerializer.Serialize(
                new
                {
                    AdminId = caller.Id,
                    TenantId = caller.TenantId,
                    DelegationId = delegation.Id,
                    IncidentTicketId = ticket,
                    Scopes = requested,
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
                    "CRITICAL: Break-Glass Emergency Elevation Activated",
                    $"{grantorName} activated Break-Glass elevation for incident {ticket} covering {requested.Count} scope(s) until {ends:u}.",
                    NotificationType.Error,
                    NotificationTarget.Tenant,
                    userId: caller.Id,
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
                    "Post-commit break-glass notification failed for admin {AdminId}.",
                    caller.Id
                );
            }
        }

        return new AccountDelegationItemDto(
            _idEncryption.Encrypt(delegation.Id),
            _idEncryption.Encrypt(caller.Id),
            grantorName,
            _idEncryption.Encrypt(caller.Id),
            grantorName,
            requested,
            starts,
            ends,
            "Active",
            delegation.Justification
        );
    }
}
