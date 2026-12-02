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
    // ─────────────────────────────────────────────────────────────────────────
    // Shared authentication core — used by all 3 login paths.
    // Performs all security checks and issues JWT tokens.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task<Result<TokenResponse>> AuthenticateSingleAdminAsync(
        AdminEntity admin,
        AdminLoginCommand request,
        long dbQueryMs,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        var sw = new Stopwatch();

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateAdminLoginOriginAsync(
                request.RequestOrigin,
                admin.TenantId,
                admin.Tenant?.Code,
                ct
            );
            if (originError is not null)
            {
                ConstantTimePasswordVerificationHelper.VerifyDummy(
                    _passwordHasher,
                    request.Password
                );
                return originError;
            }
        }

        // Check if tenant is suspended/canceled FIRST (before IsActive check).
        // Suspension deactivates all admins, so we want users to see the real reason
        // instead of a generic "account deactivated" message.
        if (admin.Tenant != null && admin.Tenant.IsSuspended)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            var isCanceled = admin.Tenant.SuspensionType == "Canceled";
            var reason = admin.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Tenant is {admin.Tenant.SuspensionType}: {reason}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        // GAP-M5 FIX: Also block login when the tenant is administratively deactivated (IsActive = false).
        // This is distinct from IsSuspended (payment-driven) — IsActive is a manual admin toggle.
        if (admin.TenantId.HasValue && admin.Tenant != null && !admin.Tenant.IsActive)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Tenant is deactivated (IsActive = false)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (!admin.IsActive)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account deactivated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated || string.IsNullOrEmpty(admin.PasswordHash))
        {
            // PWD-04 & PWD-06: Never trigger unauthenticated setup email resend or reveal
            // masked emails / activation status before password verification; perform uniform dummy hash work.
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Account not activated",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Account locked until {admin.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        var (ssoError, usedBreakGlass) = await TenantSsoPolicyHelper.EvaluateAdminLoginAsync(
            admin,
            request.BreakGlass,
            _securityPolicyService,
            _tenantRepository,
            _auditService,
            ct
        );
        if (ssoError is not null)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                "Local password login rejected: tenant enforces SsoOnly",
                ct
            );
            return ssoError;
        }

        // Verify password
        sw.Start();
        var isPasswordValid = admin.VerifyPassword(request.Password, _passwordHasher.Verify);
        sw.Stop();
        var pwdHashMs = sw.ElapsedMilliseconds;

        if (!isPasswordValid)
        {
            var (maxAttempts, lockoutMinutes) = await ResolveEffectiveLockoutAsync(
                admin.TenantId,
                ct
            );
            var wasLockedBefore = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
            admin.RecordFailedAttempt(maxAttempts, lockoutMinutes);
            var wasLocked = admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow;
            if (wasLocked)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"Admin '{request.Identifier}' locked after {admin.FailedLoginAttempts} failed attempts",
                    ct
                );
            }
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                wasLocked ? "Account locked" : "Invalid password",
                ct
            );

            if (wasLocked && !wasLockedBefore)
            {
                await SendLockoutAlertAsync(admin, lockoutMinutes, ct);
            }

            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (usedBreakGlass)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.BreakGlassLocalLoginUsed,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        AdminId = admin.Id,
                        admin.Username,
                        admin.TenantId,
                        request.IpAddress,
                    }
                ),
                ct
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    StaySignedIn: request.StaySignedIn,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TwoFactorSource: "login",
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
                return issued.Error;

            if (!issued.Value.UsedPendingTicketChallenge)
            {
                _ = _auditService
                    .LogLoginAttemptAsync(
                        request.Identifier,
                        true,
                        true,
                        null,
                        CancellationToken.None
                    )
                    .ContinueWith(
                        t =>
                            _logger.LogWarning(
                                t.Exception,
                                "Audit log failed for login: {Identifier}",
                                request.Identifier
                            ),
                        TaskContinuationOptions.OnlyOnFaulted
                    );
            }

            return issued.Value.Tokens;
        }

        // Check 2FA BEFORE persisting password expiry so stage order remains Credentials -> 2FA -> MustChangePassword.
        if (admin.IsTwoFactorEnabled)
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueAsync(admin.Id, "login", request.StaySignedIn, ct)
                : null;
            return new TokenResponse(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true,
                StaySignedIn: request.StaySignedIn,
                TwoFactorPendingToken: pendingToken
            );
        }

        return await IssueLegacyDirectAdminSessionAsync(
            admin,
            request,
            dbQueryMs,
            pwdHashMs,
            sw,
            totalSw,
            ct
        );
    }
}
