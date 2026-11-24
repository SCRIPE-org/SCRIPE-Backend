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
    /// Discovers all workspaces matching the login email, verifies credentials against each,
    /// persists lockout state, and returns either direct authentication or a workspace picker.
    /// </summary>
    private async Task<Result<TokenResponse>> DiscoverEmailWorkspacesAsync(
        AdminLoginCommand request,
        Stopwatch sw,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        // ── CASE B-EMAIL: Cross-tenant discovery ─────────────────────────────────
        // Load ALL admin records for this email across ALL tenants (platform + all tenants).
        // This includes admins where the password is wrong — the hybrid picker shows them
        // all, with different visual states based on IsPasswordVerified + IsLocked.
        sw.Start();
        // CRITICAL: Use the tracked version (no AsNoTracking) so that mutations below
        // (FailedLoginAttempts++, LockoutEnd) are persisted by SaveChangesAsync.
        // FindByEmailAcrossTenantsAsync uses AsNoTracking (read-only use only).
        var allAdmins = await _adminRepository.GetAllByEmailForLoginDiscoveryAsync(
            request.Identifier,
            ct
        );
        sw.Stop();

        if (allAdmins.Count == 0)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "No admin found for this email",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Validate password against ALL matches ────────────────────────────────
        // Each workspace is evaluated independently:
        //   • Locked admins   → IsLocked = true, LockedUntil = lockout expiry
        //   • Wrong password  → IsPasswordVerified = false (still shown, can unlock inline)
        //   • Right password  → IsPasswordVerified = true
        //   • Suspended/deactivated → IsDisabled = true (shown but non-clickable)
        // Failed attempts incremented only on wrong-password workspaces.
        // We always save lockout/attempt updates to prevent probing.

        var workspaceResults =
            new List<(AdminEntity Admin, bool PwdVerified, bool IsLocked, DateTime? LockedUntil)>();
        var anyChanges = false;
        var freshlyLockedOut = new List<(AdminEntity Admin, int LockoutMinutes)>();

        foreach (var candidate in allAdmins)
        {
            // ── Lockout check ────────────────────────────────────────────────────
            if (candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow)
            {
                workspaceResults.Add(
                    (candidate, PwdVerified: false, IsLocked: true, candidate.LockoutEnd)
                );
                continue;
            }

            // ── Password check ───────────────────────────────────────────────────
            var pwdValid = candidate.VerifyPassword(request.Password, _passwordHasher.Verify);
            if (pwdValid)
            {
                candidate.ResetFailedAttempts();
                anyChanges = true;
                workspaceResults.Add((candidate, PwdVerified: true, IsLocked: false, null));
            }
            else
            {
                anyChanges = true;
                // Reaching this branch already implies the candidate was not locked a moment
                // ago (the guard above would have continue'd), so LockoutEnd transitioning to
                // a future value here is always a FRESH lockout — never a repeat of one already
                // in effect. Compared explicitly anyway so the alert trigger stays correct if
                // that guard is ever restructured.
                var wasLockedBefore =
                    candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow;
                var (maxAttempts, lockoutMinutes) = await ResolveEffectiveLockoutAsync(
                    candidate.TenantId,
                    ct
                );
                candidate.RecordFailedAttempt(maxAttempts, lockoutMinutes);
                var isLockedAfter =
                    candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow;
                if (isLockedAfter)
                {
                    await _auditService.LogSecurityEventAsync(
                        AuditEventTypes.AccountLocked,
                        $"Admin '{request.Identifier}' locked after {candidate.FailedLoginAttempts} failed attempts (tenant: {candidate.TenantId?.ToString() ?? "platform"})",
                        ct
                    );
                    workspaceResults.Add(
                        (candidate, PwdVerified: false, IsLocked: true, candidate.LockoutEnd)
                    );

                    if (!wasLockedBefore)
                    {
                        freshlyLockedOut.Add((candidate, lockoutMinutes));
                    }
                }
                else
                {
                    workspaceResults.Add((candidate, PwdVerified: false, IsLocked: false, null));
                }
            }
        }

        // Persist failed attempt / lockout changes
        if (anyChanges)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        // Alert AFTER the lockout is durable — one workspace can lock out independently of
        // the others matched by this email, so each gets its own alert.
        foreach (var (admin, lockoutMinutes) in freshlyLockedOut)
        {
            await SendLockoutAlertAsync(admin, lockoutMinutes, ct);
        }

        var passwordVerifiedAdmins = workspaceResults
            .Where(r => r.PwdVerified)
            .Select(r => r.Admin)
            .ToList();

        // ── No valid password match at all and all accounts are locked ───────────
        var allLocked2 = workspaceResults.All(r => r.IsLocked);
        if (allLocked2 && passwordVerifiedAdmins.Count == 0)
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "All matching accounts are locked",
                ct
            );
            var earliestLockout = workspaceResults
                .Where(r => r.IsLocked && r.LockedUntil.HasValue)
                .OrderBy(r => r.LockedUntil)
                .Select(r => r.LockedUntil)
                .FirstOrDefault();
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, earliestLockout)
            );
        }

        // ── Security Check: If no password is verified for any workspace, return invalid credentials ──
        if (passwordVerifiedAdmins.Count == 0)
        {
            // If the user's account is pending first-time setup (unactivated),
            // they don't have an established password yet. If this email matches
            // a single unactivated account, trigger the auto-resend activation flow.
            if (allAdmins.Count == 1 && !allAdmins[0].IsAccountActivated)
            {
                return await AuthenticateSingleAdminAsync(
                    allAdmins[0],
                    request,
                    sw.ElapsedMilliseconds,
                    totalSw,
                    ct
                );
            }

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                false,
                "Invalid credentials - no password verified for any workspace",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        // ── Single password-verified workspace → authenticate directly ───────────
        if (
            passwordVerifiedAdmins.Count == 1
            && workspaceResults.All(r => r.PwdVerified || r.IsLocked)
        )
        {
            // All workspaces either match or are locked — if only 1 matches, go straight in
            var onlyMatch = workspaceResults.Where(r => r.PwdVerified).Select(r => r.Admin).First();
            // But only auto-login if there's only 1 workspace total, otherwise show picker
            if (workspaceResults.Count == 1)
            {
                return await AuthenticateSingleAdminAsync(
                    onlyMatch,
                    request,
                    sw.ElapsedMilliseconds,
                    totalSw,
                    ct
                );
            }
        }

        // ── Build workspace list for picker (all workspaces, mixed states) ───────
        var workspaces = workspaceResults
            .Select(r =>
            {
                var a = r.Admin;
                var isDisabled = false;
                string? disabledReason = null;

                // Suspended/cancelled tenant takes priority over other states
                if (a.Tenant?.IsSuspended == true)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.tenantSuspended"];
                }
                // GAP-M5: Also disable workspaces for administratively deactivated tenants
                else if (a.TenantId.HasValue && a.Tenant?.IsActive == false)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.tenantDeactivated"];
                }
                else if (!a.IsActive)
                {
                    isDisabled = true;
                    disabledReason = _l["auth.accountDeactivated"];
                }

                return new WorkspaceChoiceDto(
                    TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                    TenantCode: a.Tenant?.Code ?? "",
                    TenantName: a.Tenant?.Name
                        ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                    LogoUrl: a.Tenant?.Settings?.LogoUrl,
                    IsPlatformAdmin: a.TenantId == null,
                    IsActivated: a.IsAccountActivated,
                    IsDisabled: isDisabled,
                    DisabledReason: disabledReason,
                    IsPasswordVerified: r.PwdVerified,
                    IsLocked: r.IsLocked,
                    LockedUntil: r.LockedUntil
                );
            })
            .ToList();

        try
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                false,
                $"Hybrid workspace picker — {workspaceResults.Count} total, {passwordVerifiedAdmins.Count} password-verified",
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to log hybrid workspace picker login audit event");
        }

        return new TokenResponse(
            AccessToken: null!,
            RefreshToken: null!,
            ExpiresAt: DateTime.MinValue,
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces
        );
    }
}
