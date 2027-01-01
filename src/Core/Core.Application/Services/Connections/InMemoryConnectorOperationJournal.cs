using System.Collections.Concurrent;
using Core.Application.Abstractions.Connections;
using Core.Application.Common;

namespace Core.Application.Services.Connections;

/// <summary>
/// Thread-safe in-memory operation journal enforcing pre-call intent persistence, immutable
/// connection/account/idempotency identity pinning, and sanitized secret-free diagnostics.
/// </summary>
public sealed class InMemoryConnectorOperationJournal : IConnectorOperationJournal
{
    private static readonly string[] ForbiddenDiagnosticFragments =
    [
        "://",
        "?",
        "=",
        "secret",
        "token",
        "password",
        "authorization",
        "bearer ",
        "sk_live_",
        "sk_test_",
        "sc_live_",
        "sc_stage_",
        "sc_dev_",
        "sc_test_",
        "whsec_",
        "enc:",
        "scr_pat_",
    ];

    private readonly ConcurrentDictionary<
        (Guid TenantId, string OperationKey),
        ConnectorOperationRecord
    > _records = new();

    private readonly ConcurrentDictionary<(Guid Tenant, string Key), OperationLease> _active =
        new();

    private sealed class OperationLease(
        InMemoryConnectorOperationJournal owner,
        (Guid Tenant, string Key) key
    ) : IDisposable
    {
        // Only remove this instance so repeated disposal cannot unlock a later request.
        public void Dispose() => owner._active.TryRemove(new(key, this));
    }

    /// <inheritdoc />
    public IDisposable? TryAcquireOperation(Guid tenantId, string operationKey)
    {
        var key = (tenantId, operationKey.Trim());
        var lease = new OperationLease(this, key);
        return _active.TryAdd(key, lease) ? lease : null;
    }

    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new <see cref="InMemoryConnectorOperationJournal"/>.</summary>
    public InMemoryConnectorOperationJournal(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public Task<ConnectorOperationRecord?> GetAsync(
        Guid tenantId,
        string operationKey,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(operationKey))
            return Task.FromResult<ConnectorOperationRecord?>(null);

        _records.TryGetValue((tenantId, operationKey.Trim()), out var record);
        return Task.FromResult<ConnectorOperationRecord?>(record);
    }

    /// <inheritdoc />
    public Task<Result<ConnectorOperationRecord>> RecordIntentBeforeCallAsync(
        ConnectorOperationRecord intent,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.TenantId == Guid.Empty)
        {
            return Task.FromResult(
                Result.Failure<ConnectorOperationRecord>(
                    Error.Validation("Connector.InvalidTenant", "TenantId cannot be empty.")
                )
            );
        }

        if (string.IsNullOrWhiteSpace(intent.OperationKey))
        {
            return Task.FromResult(
                Result.Failure<ConnectorOperationRecord>(
                    Error.Validation(
                        "Connector.InvalidOperationKey",
                        "OperationKey cannot be empty."
                    )
                )
            );
        }

        var normalizedKey = intent.OperationKey.Trim();
        var sanitizedIntent = intent with
        {
            OperationKey = normalizedKey,
            SanitizedDiagnosticCode = SanitizeDiagnosticCode(intent.SanitizedDiagnosticCode),
        };

        var stored = _records.GetOrAdd((intent.TenantId, normalizedKey), sanitizedIntent);
        if (
            stored.ConnectionId != sanitizedIntent.ConnectionId
            || !string.Equals(
                stored.ExternalAccountId,
                sanitizedIntent.ExternalAccountId,
                StringComparison.Ordinal
            )
            || !string.Equals(
                stored.ProviderKey,
                sanitizedIntent.ProviderKey,
                StringComparison.OrdinalIgnoreCase
            )
            || !string.Equals(
                stored.IdempotencyKey ?? string.Empty,
                sanitizedIntent.IdempotencyKey ?? string.Empty,
                StringComparison.Ordinal
            )
            || stored.Safety != sanitizedIntent.Safety
        )
        {
            return Task.FromResult(
                Result.Failure<ConnectorOperationRecord>(
                    Error.Conflict(
                        "Connector.OperationIdentityMismatch",
                        "Existing operation intent is pinned to a different connection, account, or idempotency key."
                    )
                )
            );
        }

        return Task.FromResult(Result.Success(stored));
    }

    /// <inheritdoc />
    public Task<ConnectorOperationRecord> UpdateStateAsync(
        Guid tenantId,
        string operationKey,
        ConnectorOperationExecutionStatus status,
        int attemptCount,
        ConnectionHealthFailureCategory failureCategory = ConnectionHealthFailureCategory.None,
        string? diagnosticCode = null,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        if (string.IsNullOrWhiteSpace(operationKey))
            throw new ArgumentException("OperationKey cannot be empty.", nameof(operationKey));

        var normalizedKey = operationKey.Trim();
        var sanitizedCode = SanitizeDiagnosticCode(diagnosticCode);
        var now = _timeProvider.GetUtcNow();

        var updated = _records.AddOrUpdate(
            (tenantId, normalizedKey),
            _ => throw new InvalidOperationException(
                "Operation intent was not persisted before state transition."
            ),
            (_, existing) =>
                existing with
                {
                    Status = status,
                    AttemptCount = Math.Max(existing.AttemptCount, attemptCount),
                    LastFailureCategory = failureCategory,
                    SanitizedDiagnosticCode = sanitizedCode ?? existing.SanitizedDiagnosticCode,
                    UpdatedAtUtc = now,
                }
        );

        return Task.FromResult(updated);
    }

    internal static string? SanitizeDiagnosticCode(string? diagnosticCode)
    {
        if (string.IsNullOrWhiteSpace(diagnosticCode))
            return null;

        var trimmed = diagnosticCode.Trim();
        foreach (var fragment in ForbiddenDiagnosticFragments)
        {
            if (trimmed.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                return "Connector.RedactedDiagnosticCode";
        }

        return trimmed.Length <= 128
            && trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')
            ? trimmed
            : "Connector.RedactedDiagnosticCode";
    }
}
