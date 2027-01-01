using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Domain.Entities;

namespace Integrations.Application.Services;

/// <summary>
/// Expiration validation and audit-event helpers shared by <c>UpdateApiKeyCommandHandler</c>.
/// </summary>
internal static class ApiKeyUpdatePolicyHelper
{
    internal readonly record struct ExpirationResolution(
        bool Changed,
        DateTime? PreviousUtc,
        DateTime? TargetUtc
    );

    internal static Result<ExpirationResolution> TryResolveExpiration(
        ApiKey key,
        DateTime? requestedExpiresAt,
        bool clearExpiration
    )
    {
        if (requestedExpiresAt.HasValue && clearExpiration)
        {
            return Result.Failure<ExpirationResolution>(
                Error.Validation(
                    "ApiKey.ConflictingExpiration",
                    "Cannot specify both ExpiresAt and ClearExpiration."
                )
            );
        }

        DateTime? previousExpiresAt = key.ExpiresAt.HasValue
            ? DateTime.SpecifyKind(key.ExpiresAt.Value, DateTimeKind.Utc)
            : null;
        if (clearExpiration)
        {
            return Result.Success(
                new ExpirationResolution(previousExpiresAt.HasValue, previousExpiresAt, null)
            );
        }

        if (requestedExpiresAt is not DateTime rawExpiresAt)
        {
            return Result.Success(
                new ExpirationResolution(false, previousExpiresAt, previousExpiresAt)
            );
        }

        if (rawExpiresAt.Kind == DateTimeKind.Unspecified)
        {
            return Result.Failure<ExpirationResolution>(
                Error.Validation(
                    "ApiKey.InvalidExpiration",
                    "Expiration timestamp must include an explicit UTC offset."
                )
            );
        }

        var normalizedExpiresAt = rawExpiresAt.ToUniversalTime();
        if (
            normalizedExpiresAt <= DateTime.UtcNow
            || normalizedExpiresAt >= DateTime.MaxValue.Date
        )
        {
            return Result.Failure<ExpirationResolution>(
                Error.Validation(
                    "ApiKey.InvalidExpiration",
                    "Expiration date must be a valid future UTC timestamp."
                )
            );
        }

        return Result.Success(
            new ExpirationResolution(
                previousExpiresAt != normalizedExpiresAt,
                previousExpiresAt,
                normalizedExpiresAt
            )
        );
    }

    internal static async Task LogChangesAsync(
        IAuditService? auditService,
        IIdEncryptionService idEncryption,
        Guid keyId,
        bool expirationChanged,
        DateTime? previousExpiresAt,
        DateTime? updatedExpiresAt,
        bool ownerChanged,
        Guid? previousOwnerId,
        Guid? updatedOwnerId,
        CancellationToken ct
    )
    {
        if (auditService is null)
            return;
        if (expirationChanged)
        {
            await auditService.LogEntityChangeAsync(
                eventType: "ApiKey.ExpirationUpdated",
                entityType: "ApiKey",
                entityId: keyId.ToString("D"),
                oldValues: JsonSerializer.Serialize(
                    new { expiresAt = previousExpiresAt?.ToString("O") }
                ),
                newValues: JsonSerializer.Serialize(
                    new { expiresAt = updatedExpiresAt?.ToString("O") }
                ),
                changedProperties: "ExpiresAt",
                ct: ct
            );
        }

        if (ownerChanged)
        {
            var prevEnc = previousOwnerId is { } prev ? idEncryption.Encrypt(prev) : null;
            var nextEnc = updatedOwnerId is { } next ? idEncryption.Encrypt(next) : null;
            await auditService.LogEntityChangeAsync(
                eventType: "ApiKey.OwnerTransferred",
                entityType: "ApiKey",
                entityId: keyId.ToString("D"),
                oldValues: JsonSerializer.Serialize(new { ownerUserId = prevEnc }),
                newValues: JsonSerializer.Serialize(new { ownerUserId = nextEnc }),
                changedProperties: "OwnerUserId",
                ct: ct
            );
        }
    }
}
