using System.Text.Json;
using Core.Application.Common;
using Integrations.Domain.Entities;

namespace Integrations.Application.Commands;

public sealed partial class UpdateApiKeyCommandHandler
{
    private static Result<(bool Changed, DateTime? PreviousUtc, DateTime? TargetUtc)>
        TryResolveExpiration(ApiKey key, DateTime? requestedExpiresAt, bool clearExpiration)
    {
        if (requestedExpiresAt.HasValue && clearExpiration)
        {
            return Result.Failure<(bool, DateTime?, DateTime?)>(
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
                (previousExpiresAt.HasValue, previousExpiresAt, (DateTime?)null)
            );
        }

        if (requestedExpiresAt is not DateTime rawExpiresAt)
        {
            return Result.Success((false, previousExpiresAt, previousExpiresAt));
        }

        if (rawExpiresAt.Kind == DateTimeKind.Unspecified)
        {
            return Result.Failure<(bool, DateTime?, DateTime?)>(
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
            return Result.Failure<(bool, DateTime?, DateTime?)>(
                Error.Validation(
                    "ApiKey.InvalidExpiration",
                    "Expiration date must be a valid future UTC timestamp."
                )
            );
        }

        return Result.Success(
            (
                previousExpiresAt != normalizedExpiresAt,
                previousExpiresAt,
                (DateTime?)normalizedExpiresAt
            )
        );
    }

    private Task LogExpirationUpdatedAsync(
        Guid keyId,
        DateTime? previousExpiresAt,
        DateTime? updatedExpiresAt,
        CancellationToken ct
    ) =>
        _auditService!.LogEntityChangeAsync(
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
