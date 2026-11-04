using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Common;

namespace Core.Application.Idempotency;

/// <summary>
/// Shared platform-wide helper for canonical idempotency key hashing, payload fingerprinting,
/// snapshot serialization, constant-time hash verification, and standardized conflict errors.
/// </summary>
public static class IdempotencyReceiptHelper
{
    private static readonly JsonSerializerOptions SnapshotSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    /// <summary>
    /// Default retention window (24 hours) for idempotency receipts.
    /// </summary>
    public static readonly TimeSpan DefaultTtl = IdempotencyConstants.DefaultTtl;

    /// <summary>
    /// Standard 409 Conflict error returned when a client reuses an <c>Idempotency-Key</c>
    /// with a different request payload within the same scope.
    /// </summary>
    public static Error PayloadMismatchError =>
        Error.Conflict(
            "idempotency.payload_mismatch",
            "This Idempotency-Key has already been used with a different request payload."
        );

    /// <summary>
    /// Standard 409 Conflict error returned when a concurrent request with the same
    /// <c>Idempotency-Key</c> is still in progress.
    /// </summary>
    public static Error InProgressConflictError =>
        Error.Conflict(
            "idempotency.in_progress",
            "An identical request with this Idempotency-Key is currently being processed."
        );

    /// <summary>
    /// Computes the canonical lowercase 64-character SHA-256 hex digest of a normalized idempotency key.
    /// </summary>
    public static string ComputeKeyHash(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        return IdempotencyFingerprint.ComputeSha256(idempotencyKey.Trim());
    }

    /// <summary>
    /// Computes the canonical lowercase 64-character SHA-256 hex digest of a request payload.
    /// </summary>
    public static string ComputePayloadHash<TPayload>(TPayload payload) =>
        IdempotencyFingerprint.ComputeFromJson(payload);

    /// <summary>
    /// Performs constant-time comparison between two SHA-256 hex digests.
    /// </summary>
    public static bool HashesMatch(string? expectedHexHash, string? actualHexHash) =>
        IdempotencyFingerprint.HashesMatch(expectedHexHash, actualHexHash);

    /// <summary>
    /// Serializes a response snapshot DTO into compact JSON for receipt storage.
    /// </summary>
    public static string SerializeSnapshot<TResponse>(TResponse response) =>
        JsonSerializer.Serialize(response, SnapshotSerializerOptions);

    /// <summary>
    /// Deserializes a stored JSON receipt snapshot back into the target response DTO.
    /// </summary>
    public static TResponse? DeserializeSnapshot<TResponse>(string? snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson))
        {
            return default;
        }

        return JsonSerializer.Deserialize<TResponse>(snapshotJson, SnapshotSerializerOptions);
    }
}
