using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Zero-downtime key rotation service for field encryption keys.
///
/// Strategy:
/// 1. Generate new key → set as FieldEncryption:Key, move old key to PreviousKey
/// 2. FieldEncryptionService now encrypts with new key, decrypts with both
/// 3. KeyRotationJob re-encrypts existing data from old key → new key
/// 4. When complete, remove PreviousKey
///
/// In development: since DB will be wiped, rotation is mostly infrastructure prep.
/// </summary>
public sealed class KeyRotationService : IKeyRotationService
{
    private readonly IOptions<FieldEncryptionOptions> _options;
    private readonly ILogger<KeyRotationService> _logger;

    // Rotation state (persisted in configuration for production)
    private bool _isRotating;
    private double _percentComplete;
    private int _recordsProcessed;
    private int _totalRecords;
    private DateTime? _rotationStartedAt;
    private DateTime? _lastRotationDate;

    public KeyRotationService(
        IOptions<FieldEncryptionOptions> options,
        ILogger<KeyRotationService> logger
    )
    {
        _options = options;
        _logger = logger;
    }

    public Task<KeyRotationResult> InitiateRotationAsync(CancellationToken ct = default)
    {
        if (_isRotating)
        {
            return Task.FromResult(new KeyRotationResult(
                false,
                GetActiveKeyId(),
                "Key rotation is already in progress."
            ));
        }

        _isRotating = true;
        _rotationStartedAt = DateTime.UtcNow;
        _percentComplete = 0;
        _recordsProcessed = 0;

        _logger.LogInformation(
            "[KeyRotation] Initiated key rotation at {StartedAt}. Active key: {KeyId}",
            _rotationStartedAt,
            GetActiveKeyId()
        );

        // In production, this would:
        // 1. Generate a new key
        // 2. Update configuration (appsettings / Key Vault)
        // 3. Queue a background re-encryption job
        // For dev, we just mark the infrastructure as ready.

        return Task.FromResult(new KeyRotationResult(true, GetActiveKeyId()));
    }

    public Task<KeyRotationStatus> GetStatusAsync(CancellationToken ct = default)
    {
        return Task.FromResult(new KeyRotationStatus(
            IsInProgress: _isRotating,
            PercentComplete: _percentComplete,
            RecordsProcessed: _recordsProcessed,
            TotalRecords: _totalRecords,
            ActiveKeyId: GetActiveKeyId(),
            PreviousKeyId: _options.Value.PreviousKey != null
                ? ComputeKeyId(_options.Value.PreviousKey)
                : null,
            StartedAt: _rotationStartedAt,
            EstimatedCompletionAt: _isRotating && _percentComplete > 0
                ? _rotationStartedAt?.AddMinutes(
                    (DateTime.UtcNow - _rotationStartedAt.Value).TotalMinutes
                    / _percentComplete * 100
                )
                : null
        ));
    }

    public string GetActiveKeyId() =>
        ComputeKeyId(_options.Value.Key);

    public bool IsRotationOverdue()
    {
        if (_lastRotationDate == null) return false;
        var daysSinceRotation = (DateTime.UtcNow - _lastRotationDate.Value).TotalDays;
        return daysSinceRotation > _options.Value.RotationIntervalDays;
    }

    public DateTime? GetLastRotationDate() => _lastRotationDate;

    /// <summary>
    /// Called by KeyRotationJob to report progress.
    /// </summary>
    internal void ReportProgress(int processed, int total)
    {
        _recordsProcessed = processed;
        _totalRecords = total;
        _percentComplete = total > 0 ? (double)processed / total * 100 : 0;

        if (processed >= total)
        {
            _isRotating = false;
            _lastRotationDate = DateTime.UtcNow;
            _logger.LogInformation(
                "[KeyRotation] Completed. {Processed}/{Total} records re-encrypted.",
                processed,
                total
            );
        }
    }

    /// <summary>
    /// Computes a short identifier for a key (first 8 chars of SHA-256 hash).
    /// Used for logging and diagnostics — never exposes the actual key.
    /// </summary>
    private static string ComputeKeyId(string key)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(key)
        );
        return Convert.ToHexString(hash[..4]).ToLowerInvariant();
    }
}
