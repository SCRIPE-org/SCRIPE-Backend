using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Password history retention, post-commit revocation cache stamping, security audit logging,
/// and notification helpers for <see cref="PasswordMutationService"/>.
/// </summary>
public sealed partial class PasswordMutationService
{
    /// <inheritdoc />
    public async Task<DateTimeOffset?> PublishPasswordChangedSideEffectsAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string? email,
        string displayName,
        string username,
        PasswordMutationKind kind,
        bool markRevocationCache = true,
        bool sendNotificationEmail = true,
        string? auditDetailJson = null,
        CancellationToken ct = default
    )
    {
        if (principalType == PasswordPrincipalType.Admin)
        {
            _auditHubSubscriptions.RequestAdminRevocation(principalId);
            if (_sudoService is not null)
                await _sudoService.LockAsync(principalId, ct);
        }

        DateTimeOffset? revocationCutoff = null;
        if (markRevocationCache)
        {
            revocationCutoff = await _revocationCache.MarkRevokedAsync(principalId, ct);
        }

        await LogAuditAsync(principalType, principalId, username, kind, auditDetailJson, ct);

        if (sendNotificationEmail && !string.IsNullOrWhiteSpace(email))
        {
            await SendPasswordChangedEmailSafeAsync(email, displayName, ct);
        }

        return revocationCutoff;
    }

    private async Task AppendPasswordHistoryAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string? previousHash,
        string newHash,
        Guid? tenantId,
        DateTime now,
        CancellationToken ct
    )
    {
        var policy = await _securityPolicyService.GetPasswordPolicyAsync(tenantId, ct);
        if (policy is null || policy.HistoryCount <= 0)
        {
            return;
        }

        var addedCount = 0;

        // Backfill previous hash if this account has no history rows yet and retention > 1
        // so reverting to the immediate pre-migration password stays blocked.
        if (policy.HistoryCount > 1 && !string.IsNullOrEmpty(previousHash))
        {
            var existing = await _passwordHistoryRepository.GetRecentHashesAsync(
                principalType,
                principalId,
                1,
                ct
            );
            if (existing.Count == 0)
            {
                await _passwordHistoryRepository.AddAsync(
                    new PasswordHistory
                    {
                        Id = Guid.NewGuid(),
                        PrincipalType = principalType,
                        PrincipalId = principalId,
                        PasswordHash = previousHash,
                        RecordedAtUtc = now.AddMilliseconds(-1)
                    },
                    ct
                );
                addedCount++;
            }
        }

        await _passwordHistoryRepository.AddAsync(
            new PasswordHistory
            {
                Id = Guid.NewGuid(),
                PrincipalType = principalType,
                PrincipalId = principalId,
                PasswordHash = newHash,
                RecordedAtUtc = now
            },
            ct
        );
        addedCount++;

        await _passwordHistoryRepository.PruneExcessAsync(
            principalType,
            principalId,
            Math.Max(0, policy.HistoryCount - addedCount),
            ct
        );
    }

    private async Task LogAuditAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string username,
        PasswordMutationKind kind,
        string? auditDetailJson,
        CancellationToken ct
    )
    {
        var eventType = kind switch
        {
            PasswordMutationKind.PasswordResetOtp => AuditEventTypes.PasswordReset,
            PasswordMutationKind.PasswordResetMagicLink => AuditEventTypes.PasswordReset,
            PasswordMutationKind.AdminReset => AuditEventTypes.PasswordReset,
            PasswordMutationKind.AccountActivation => AuditEventTypes.AccountActivated,
            PasswordMutationKind.ManualSetup => AuditEventTypes.ManualAccountSetup,
            _ => AuditEventTypes.PasswordChanged
        };

        var detail =
            auditDetailJson
            ?? JsonSerializer.Serialize(
                new
                {
                    PrincipalType = principalType.ToString(),
                    PrincipalId = principalId,
                    Username = username,
                    Kind = kind.ToString()
                }
            );

        await _auditService.LogSecurityEventAsync(eventType, detail, ct);
    }

    private async Task SendPasswordChangedEmailSafeAsync(
        string recipientEmail,
        string displayName,
        CancellationToken ct
    )
    {
        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Auth)
                .SendTemplatedEmailAsync(
                    recipientEmail,
                    "PasswordChanged",
                    new Dictionary<string, string> { { "UserName", displayName } },
                    ct
                );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password-changed notification email");
        }
    }

    private static string ResolveRevocationReason(PasswordMutationOptions options) =>
        options.RevocationReason
        ?? options.Kind switch
        {
            PasswordMutationKind.PasswordResetOtp =>
                "Password reset via OTP — all sessions revoked (OWASP V3.3.3)",
            PasswordMutationKind.PasswordResetMagicLink =>
                "Password reset via recovery link — all sessions revoked (OWASP V3.3.3)",
            PasswordMutationKind.AdminReset => "Admin password reset — all sessions revoked",
            PasswordMutationKind.ForceChange => "Mandatory password change completed",
            _ => "Password changed — prior sessions revoked"
        };
}
