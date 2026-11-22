using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Idempotency;

/// <summary>
/// A tenant- and operation-scoped idempotency key. Two calls are duplicates of each
/// other only when <see cref="TenantId"/>, <see cref="OperationName"/>, and
/// <see cref="Key"/> all match — a caller-supplied key is never meaningful across
/// tenants or across different operations.
/// </summary>
public sealed record IdempotencyKey
{
    public const int MaxKeyLength = IdempotencyConstants.MaxKeyLength;

    private IdempotencyKey(Guid tenantId, string operationName, string key)
    {
        TenantId = tenantId;
        OperationName = operationName;
        Key = key;
    }

    public Guid TenantId { get; }

    /// <summary>Stable identity of the operation being protected, e.g. "Booking.CreateHold".</summary>
    public string OperationName { get; }

    /// <summary>The caller-supplied idempotency token (e.g. an `Idempotency-Key` header value).</summary>
    public string Key { get; }

    public static Result<IdempotencyKey> Create(Guid tenantId, string operationName, string? key)
    {
        if (tenantId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.Required,
                "A tenant context is required for an idempotency key."
            );
        }

        if (string.IsNullOrWhiteSpace(operationName))
        {
            return Error.Validation(
                ErrorCodes.Required,
                "Operation name is required for an idempotency key."
            );
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return Error.Validation(ErrorCodes.Required, "Idempotency key is required.");
        }

        if (key.Length > MaxKeyLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                $"Idempotency key must not exceed {MaxKeyLength} characters."
            );
        }

        return Result.Success(new IdempotencyKey(tenantId, operationName, key));
    }

    /// <summary>
    /// Stable, collision-free identity string for consumers that need a single storage key.
    /// Escaping keeps the separator inside operation names and caller keys unambiguous while
    /// preserving the existing representation for values that contain no reserved characters.
    /// </summary>
    public string ToStorageKey() =>
        $"{TenantId:D}:{Uri.EscapeDataString(OperationName)}:{Uri.EscapeDataString(Key)}";
}
