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
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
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
        Error? originMismatchError = null;
        Error? ssoOnlyRejectionError = null;

        foreach (var candidate in allAdmins)
        {
            if (_authOriginPolicyEvaluator is not null)
            {
                var originErr = await _authOriginPolicyEvaluator.ValidateAdminLoginOriginAsync(
                    request.RequestOrigin,
                    candidate.TenantId,
                    candidate.Tenant?.Code,
                    ct
                );
                if (originErr is not null)
                {
                    originMismatchError ??= originErr;
                    ConstantTimePasswordVerificationHelper.VerifyDummy(
                        _passwordHasher,
                        request.Password
                    );
                    continue;
                }
            }

            var (ssoErr, _) = await TenantSsoPolicyHelper.EvaluateAdminLoginAsync(
                candidate,
                request.BreakGlass,
                _securityPolicyService,
                _tenantRepository,
                _auditService,
                ct
            );
            if (ssoErr is not null)
            {
                ssoOnlyRejectionError ??= ssoErr;
                ConstantTimePasswordVerificationHelper.VerifyDummy(
                    _passwordHasher,
                    request.Password
                );
                continue;
            }

            // ── Lockout check ────────────────────────────────────────────────────
            if (candidate.LockoutEnd.HasValue && candidate.LockoutEnd > DateTime.UtcNow)
            {
                ConstantTimePasswordVerificationHelper.VerifyDummy(
                    _passwordHasher,
                    request.Password
                );
                workspaceResults.Add(
                    (candidate, PwdVerified: false, IsLocked: true, candidate.LockoutEnd)
                );
                continue;
            }

            if (!candidate.IsAccountActivated || string.IsNullOrEmpty(candidate.PasswordHash))
            {
                ConstantTimePasswordVerificationHelper.VerifyDummy(
                    _passwordHasher,
                    request.Password
                );
                workspaceResults.Add((candidate, PwdVerified: false, IsLocked: false, null));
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

        if (workspaceResults.Count == 0)
        {
            if (originMismatchError is not null)
                return originMismatchError;
            if (ssoOnlyRejectionError is not null)
                return ssoOnlyRejectionError;
        }

        // ── No valid password match at all and all accounts are locked ───────────
        var allLocked2 = workspaceResults.Count > 0 && workspaceResults.All(r => r.IsLocked);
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
            .Select(r => ToWorkspaceChoiceDto(r.Admin, r.PwdVerified, r.IsLocked, r.LockedUntil))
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
