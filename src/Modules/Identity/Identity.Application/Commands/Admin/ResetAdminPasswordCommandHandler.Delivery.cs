using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

public sealed partial class ResetAdminPasswordCommandHandler
{
    private async Task<Result> PersistAndDispatchResetLinkAsync(
        Identity.Domain.Entities.Admin admin,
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
                    admin.TenantId ?? Guid.Empty,
                    txCt
                );
                await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
                    normalizedEmail,
                    PasswordResetToken.PurposeResetGrant,
                    now,
                    admin.TenantId ?? Guid.Empty,
                    txCt
                );
                await _passwordResetTokenRepository.AddAsync(resetToken, txCt);
                await _refreshTokenRepository.RevokeAllForAdminAsync(
                    admin.Id,
                    "Password reset initiated by administrator — sessions revoked",
                    txCt
                );
                await _unitOfWork.SaveChangesAsync(txCt);
            },
            ct
        );

        var baseResetUrl = admin.TenantId.HasValue && admin.Tenant is not null
            ? await _tenantUrlResolver.GetTenantUrlAsync(
                admin.TenantId.Value,
                admin.Tenant.Code,
                "reset-password",
                ct
            )
            : _tenantUrlResolver.GetPlatformUrl("reset-password");
        var resetLink =
            $"{baseResetUrl}#token={rawToken}&email={Uri.EscapeDataString(normalizedEmail)}";

        var delivered = await TrySendResetEmailAsync(
            normalizedEmail,
            admin.FirstName ?? admin.Username,
            resetLink,
            ttlMinutes,
            ct
        );

        if (!delivered)
        {
            await _passwordResetTokenRepository.TryConsumeAsync(resetToken.Id, DateTime.UtcNow, ct);
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.AdminPasswordResetInitiated,
                JsonSerializer.Serialize(
                    new
                    {
                        TargetAdminId = admin.Id,
                        TargetUsername = admin.Username,
                        TenantId = admin.TenantId,
                        InitiatedByAdminId = _currentUser.Id,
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
        await _revocationCache.MarkRevokedAsync(admin.Id, ct);
        _auditHubSubscriptions.RequestAdminRevocation(admin.Id);
        if (_sudoService is not null)
        {
            await _sudoService.LockAsync(admin.Id, ct);
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.AdminPasswordResetInitiated,
            JsonSerializer.Serialize(
                new
                {
                    TargetAdminId = admin.Id,
                    TargetUsername = admin.Username,
                    TenantId = admin.TenantId,
                    InitiatedByAdminId = _currentUser.Id,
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
            _logger.LogWarning(
                ex,
                "Failed to deliver admin-initiated password reset link."
            );
            return false;
        }
    }
}
