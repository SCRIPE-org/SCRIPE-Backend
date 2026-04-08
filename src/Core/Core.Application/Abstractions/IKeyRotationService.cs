namespace Core.Application.Abstractions;

/// <summary>
/// Zero-downtime key rotation service for field encryption keys.
///
/// Dual-key rotation strategy:
/// 1. Generate new key (Key B)
/// 2. Add Key B alongside Key A (both active for decryption)
/// 3. New encryptions use Key B
/// 4. Background job re-encrypts existing data from Key A → Key B
/// 5. Remove Key A from active keys
/// Total downtime: ZERO
///
/// Applies to: FieldEncryption.Key only (IdEncryption.Key is separate).
/// Schedule: configurable — default every 90 days, alerts at 14 days before rotation.
/// </summary>
public interface IKeyRotationService
{
    /// <summary>
    /// Initiates a key rotation. Generates a new key, adds it as the active key,
    /// and queues a background re-encryption job.
    /// </summary>
    Task<KeyRotationResult> InitiateRotationAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets the current rotation status (idle, in-progress, percentage complete).
    /// </summary>
    Task<KeyRotationStatus> GetStatusAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets the current active key ID (for diagnostics).
    /// </summary>
    string GetActiveKeyId();

    /// <summary>
    /// Checks if a key rotation is overdue (beyond configured schedule).
    /// </summary>
    bool IsRotationOverdue();

    /// <summary>
    /// Gets the date of the last completed key rotation.
    /// </summary>
    DateTime? GetLastRotationDate();
}

/// <summary>
/// Result of initiating a key rotation.
/// </summary>
public record KeyRotationResult(
    bool Success,
    string NewKeyId,
    string? ErrorMessage = null
);

/// <summary>
/// Current key rotation status.
/// </summary>
public record KeyRotationStatus(
    bool IsInProgress,
    double PercentComplete,
    int RecordsProcessed,
    int TotalRecords,
    string ActiveKeyId,
    string? PreviousKeyId,
    DateTime? StartedAt,
    DateTime? EstimatedCompletionAt
);
