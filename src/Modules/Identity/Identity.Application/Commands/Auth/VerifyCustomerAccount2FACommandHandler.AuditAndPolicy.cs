using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Lockout policy, audit logging, and fallback token issuance helpers for <see cref="VerifyCustomerAccount2FACommandHandler"/>.
/// </summary>
public sealed partial class VerifyCustomerAccount2FACommandHandler
{
    private async Task<TokenResponse> IssueCustomerAccount2FAFallbackTokensAsync(
        Identity.Domain.Entities.CustomerAccount user,
        bool staySignedIn,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateCustomerAccountToken(
            user.Id,
            user.Username,
            user.TenantId
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = user.Id,
            TenantId = user.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = staySignedIn ? now.AddDays(7) : now.AddHours(24),
            AbsoluteExpiresAt = staySignedIn ? now.AddDays(30) : now.AddHours(24),
            StaySignedIn = staySignedIn,
            DeviceInfo = _currentUser.UserAgent ?? "2FA Verified Device",
            IpAddress = _currentUser.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = now;
        user.ResetFailedAttempts();
        await _unitOfWork.SaveChangesAsync(ct);
        await LogCustomerAccountLoginAttemptAsync(user.Username, true, null, ct);

        var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(
            new DateTimeOffset(now, TimeSpan.Zero)
        );
        if (expiresAt == default)
        {
            var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
            expiresAt = now.AddMinutes(minutes);
        }

        return new TokenResponse(
            accessToken,
            refreshTokenValue,
            expiresAt,
            StaySignedIn: staySignedIn,
            MustChangePassword: user.MustChangePassword
        );
    }

    private async Task RecordCustomerAccount2FAFailureAsync(
        Identity.Domain.Entities.CustomerAccount user,
        string reason,
        CancellationToken ct
    )
    {
        var maxAttempts = Math.Max(1, _securityOptions.MaxFailedAttempts);
        var lockoutMinutes = Math.Max(1, _securityOptions.LockoutMinutes);
        if (_securityPolicyService is not null)
        {
            var tenantId = user.TenantId != Guid.Empty ? user.TenantId : (Guid?)null;
            var policy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
            if (policy.Lockout.MaxAttempts > 0)
                maxAttempts = policy.Lockout.MaxAttempts;
            if (policy.Lockout.LockoutMinutes > 0)
                lockoutMinutes = policy.Lockout.LockoutMinutes;
        }

        user.RecordFailedAttempt(maxAttempts, lockoutMinutes);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_auditService is not null)
        {
            var isLocked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow;
            if (isLocked)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AccountLocked,
                    $"User '{user.Username}' locked during 2FA after {user.FailedLoginAttempts} failed attempts",
                    ct
                );
            }

            await _auditService.LogLoginAttemptAsync(
                user.Username,
                isSuccess: false,
                isAdmin: false,
                errorMessage: isLocked ? "Account locked during 2FA" : reason,
                ct
            );
        }
    }

    private Task LogCustomerAccountLoginAttemptAsync(
        string identifier,
        bool succeeded,
        string? reason,
        CancellationToken ct
    ) =>
        _auditService is null
            ? Task.CompletedTask
            : _auditService.LogLoginAttemptAsync(identifier, succeeded, isAdmin: false, reason, ct);
}
