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
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="UserLoginCommandHandler"/>.
/// </summary>
public sealed partial class UserLoginCommandHandler
{
    // ─────────────────────────────────────────────────────────────────────────
    // Shared authentication core — used by all 3 login paths.
    // Performs all security checks and issues JWT tokens.
    // ─────────────────────────────────────────────────────────────────────────
    private async Task<Result<TokenResponse>> AuthenticateSingleUserAsync(
        DomainUser user,
        UserLoginCommand request,
        long dbQueryMs,
        Stopwatch totalSw,
        CancellationToken ct
    )
    {
        var sw = new Stopwatch();

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateUserLoginOriginAsync(
                request.RequestOrigin,
                user.TenantId,
                user.Tenant?.Code,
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
        // Suspension deactivates all users, so we want users to see the real reason
        // instead of a generic "account deactivated" message.
        if (user.Tenant != null && user.Tenant.IsSuspended)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            var isCanceled = user.Tenant.SuspensionType == "Canceled";
            var reason = user.Tenant.SuspensionReason;
            var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
            var message = string.IsNullOrEmpty(reason) ? _l[locKey] : $"{_l[locKey]} — {reason}";

            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Tenant is {user.Tenant.SuspensionType}: {reason}",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, message);
        }

        // GAP-M5 FIX: Also block login when the tenant is operationally deactivated (IsActive = false).
        // This is distinct from IsSuspended (payment-driven) — IsActive is a manual user toggle.
        if (user.TenantId.HasValue && user.Tenant != null && !user.Tenant.IsActive)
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

        if (!user.IsActive)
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

        if (!user.IsAccountActivated || string.IsNullOrEmpty(user.PasswordHash))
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

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            ConstantTimePasswordVerificationHelper.VerifyDummy(_passwordHasher, request.Password);
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                true,
                $"Account locked until {user.LockoutEnd:g}",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        var (ssoError, usedBreakGlass) = await TenantSsoPolicyHelper.EvaluateUserLoginAsync(
            user,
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
        var isPasswordValid = user.VerifyPassword(request.Password, _passwordHasher.Verify);
        sw.Stop();
        var pwdHashMs = sw.ElapsedMilliseconds;

        if (!isPasswordValid)
        {
            var (maxAttempts, lockoutMinutes) = await ResolveEffectiveLockoutAsync(
                user.TenantId,
                ct
            );
            var wasLockedBefore = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            user.RecordFailedAttempt(maxAttempts, lockoutMinutes);
            var wasLocked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            if (wasLocked)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"User '{request.Identifier}' locked after {user.FailedLoginAttempts} failed attempts",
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
                await SendLockoutAlertAsync(user, lockoutMinutes, ct);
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
                        UserId = user.Id,
                        user.Username,
                        user.TenantId,
                        request.IpAddress,
                    }
                ),
                ct
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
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
        if (user.IsTwoFactorEnabled)
        {
            var pendingToken = _twoFactorTickets is not null
                ? await _twoFactorTickets.IssueAsync(user.Id, "login", request.StaySignedIn, ct)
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

        return await IssueLegacyDirectUserSessionAsync(
            user,
            request,
            dbQueryMs,
            pwdHashMs,
            sw,
            totalSw,
            ct
        );
    }
}
