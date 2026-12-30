using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.User;

public sealed partial class ResetUserPasswordCommandHandler
{
    private async Task<Result> PersistAndDispatchResetLinkAsync(
        Identity.Domain.Entities.User user,
        string normalizedEmail,
        string rawToken,
        PasswordResetToken resetToken,
        int ttlMinutes,
        string cooldownKey,
        string? reason,
        DateTime now,
        CancellationToken ct
    )
    {
        await _unitOfWork.ExecuteInTransactionAsync(
            async txCt =>
            {
                await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
                    normalizedEmail,
                    PasswordResetToken.PurposeMagicLink,
                    now,
                    user.TenantId ?? Guid.Empty,
                    txCt
                );
                await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
                    normalizedEmail,
                    PasswordResetToken.PurposeResetGrant,
                    now,
                    user.TenantId ?? Guid.Empty,
                    txCt
                );
                await _passwordResetTokenRepository.AddAsync(resetToken, txCt);
                await _refreshTokenRepository.RevokeAllForUserAsync(
                    user.Id,
                    "Password reset initiated by operator — sessions revoked",
                    txCt
                );
                await _unitOfWork.SaveChangesAsync(txCt);
            },
            ct
        );

        var baseResetUrl =
            user.TenantId.HasValue && user.Tenant is not null
                ? await _tenantUrlResolver.GetTenantUrlAsync(
                    user.TenantId.Value,
                    user.Tenant.Code,
                    "reset-password",
                    ct
                )
                : _tenantUrlResolver.GetPlatformUrl("reset-password");
        var resetLink =
            $"{baseResetUrl}#token={rawToken}&email={Uri.EscapeDataString(normalizedEmail)}";

        var delivered = await TrySendResetEmailAsync(
            normalizedEmail,
            user.FirstName ?? user.Username,
            resetLink,
            ttlMinutes,
            ct
        );

        if (!delivered)
        {
            await _passwordResetTokenRepository.TryConsumeAsync(resetToken.Id, DateTime.UtcNow, ct);
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.UserPasswordResetInitiated,
                JsonSerializer.Serialize(
                    new
                    {
                        TargetUserId = user.Id,
                        TargetUsername = user.Username,
                        TenantId = user.TenantId,
                        InitiatedByUserId = _currentUser.Id,
                        Reason = reason?.Trim(),
                        Outcome = "EmailDeliveryFailedTokenRevoked",
                    }
                ),
                ct
            );

            return Error.ServiceUnavailable(
                ErrorCodes.ServiceUnavailable,
                "Unable to deliver the password reset email right now. No active reset link was retained; please retry shortly."
            );
        }

        if (_cacheService is not null)
        {
            await _cacheService.SetAsync(
                cooldownKey,
                "1",
                TimeSpan.FromSeconds(TargetCooldownSeconds),
                ct
            );
        }

        // Immediate containment across active access tokens, Sudo step-up, and SignalR hubs.
        await _revocationCache.MarkRevokedAsync(user.Id, ct);
        _auditHubSubscriptions.RequestUserRevocation(user.Id);
        if (_sudoService is not null)
        {
            await _sudoService.LockAsync(user.Id, ct);
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.UserPasswordResetInitiated,
            JsonSerializer.Serialize(
                new
                {
                    TargetUserId = user.Id,
                    TargetUsername = user.Username,
                    TenantId = user.TenantId,
                    InitiatedByUserId = _currentUser.Id,
                    Reason = reason?.Trim(),
                    ExpiresAtUtc = resetToken.ExpiresAt,
                    Outcome = "ResetLinkSentAndSessionsRevoked",
                }
            ),
            ct
        );

        return Result.Success();
    }

    private async Task<bool> TrySendResetEmailAsync(
        string recipientEmail,
        string displayName,
        string resetLink,
        int expiresInMinutes,
        CancellationToken ct
    )
    {
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    recipientEmail,
                    "PasswordResetMagicLink",
                    new Dictionary<string, string>
                    {
                        { "ResetLink", resetLink },
                        { "ResetUrl", resetLink },
                        { "UserName", displayName },
                        { "ExpiresInMinutes", expiresInMinutes.ToString() },
                    },
                    ct
                );
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to deliver user-initiated password reset link.");
            return false;
        }
    }
}
