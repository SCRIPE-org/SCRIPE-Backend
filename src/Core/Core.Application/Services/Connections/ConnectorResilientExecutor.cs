using Core.Application.Abstractions.Connections;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services.Connections;

/// <summary>
/// Operation-aware bounded retry, circuit breaker, and pinned reconciliation executor built atop
/// W1 <see cref="IConnectorPreCallGate"/> and 3D <see cref="IConnectionLifecycleCoordinator"/>.
/// </summary>
public sealed partial class ConnectorResilientExecutor : IConnectorResilientExecutor
{
    private const int AbsoluteMaxAttempts = 10;
    private static readonly TimeSpan AbsoluteMaxRetryAfter = TimeSpan.FromMinutes(15);

    private readonly IConnectorPreCallGate _preCallGate;
    private readonly IConnectionLifecycleCoordinator _lifecycleCoordinator;
    private readonly IConnectorOperationJournal _journal;
    private readonly IConnectorCircuitBreakerRegistry _circuitBreaker;
    private readonly IConnectorDelayProvider _delayProvider;
    private readonly ILogger<ConnectorResilientExecutor> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly Func<double> _jitterSampler;

    /// <summary>Initializes a new <see cref="ConnectorResilientExecutor"/>.</summary>
    public ConnectorResilientExecutor(
        IConnectorPreCallGate preCallGate,
        IConnectionLifecycleCoordinator lifecycleCoordinator,
        IConnectorOperationJournal journal,
        IConnectorCircuitBreakerRegistry circuitBreaker,
        IConnectorDelayProvider delayProvider,
        ILogger<ConnectorResilientExecutor> logger,
        TimeProvider? timeProvider = null,
        Func<double>? jitterSampler = null
    )
    {
        ArgumentNullException.ThrowIfNull(preCallGate);
        ArgumentNullException.ThrowIfNull(lifecycleCoordinator);
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(circuitBreaker);
        ArgumentNullException.ThrowIfNull(delayProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _preCallGate = preCallGate;
        _lifecycleCoordinator = lifecycleCoordinator;
        _journal = journal;
        _circuitBreaker = circuitBreaker;
        _delayProvider = delayProvider;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _jitterSampler = jitterSampler ?? (() => Random.Shared.NextDouble());
    }

    /// <inheritdoc />
    public async Task<ConnectorResilientExecutionResult> ExecuteAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        ConnectionStateSnapshot connectionSnapshot,
        string operationKey,
        string? idempotencyKey,
        ConnectorOperationSafety safety,
        Func<IConnectorCredentialVaultHandle, int, CancellationToken, Task<ConnectorRemoteCallResponse>> remoteCallAsync,
        ConnectorExecutionPolicyOptions? options = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(connectionSnapshot);
        ArgumentNullException.ThrowIfNull(remoteCallAsync);

        if (string.IsNullOrWhiteSpace(operationKey))
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.UnauthorizedBinding,
                null,
                0,
                DiagnosticCode: "Connector.OperationKeyRequired"
            );
        }

        if (
            safety == ConnectorOperationSafety.IdempotentWrite
            && string.IsNullOrWhiteSpace(idempotencyKey)
        )
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.UnauthorizedBinding,
                null,
                0,
                DiagnosticCode: "Connector.IdempotencyKeyRequired"
            );
        }

        if (!Enum.IsDefined(safety))
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.UnauthorizedBinding,
                null,
                0,
                DiagnosticCode: "Connector.InvalidOperationSafety"
            );
        }

        var identityMismatchCode = ValidateContextMatchesSnapshot(context, connectionSnapshot);
        if (identityMismatchCode is not null)
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.AccountMismatch,
                null,
                0,
                DiagnosticCode: identityMismatchCode
            );
        }

        var now = _timeProvider.GetUtcNow();
        var readiness = _lifecycleCoordinator.EvaluateOperationReadiness(
            connectionSnapshot,
            ConnectionOperationKind.NewOutboundAction,
            now
        );
        if (!readiness.IsAllowed)
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.UnauthorizedBinding,
                null,
                0,
                DiagnosticCode: readiness.DiagnosticCode
            );
        }

        var normalizedOpKey = operationKey.Trim();
        var normalizedIdempKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : idempotencyKey.Trim();

        using var lease = _journal.TryAcquireOperation(context.TenantId, normalizedOpKey);
        if (lease is null)
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.UnknownOutcome,
                null,
                0,
                DiagnosticCode: "Connector.OperationInProgress"
            );
        }

        // Persist pinned intent BEFORE calling the provider or acquiring credentials.
        var intent = new ConnectorOperationRecord(
            context.TenantId,
            context.ProviderKey.Trim(),
            context.ConnectionId,
            context.ExternalAccountId.Trim(),
            normalizedOpKey,
            normalizedIdempKey,
            safety,
            ConnectorOperationExecutionStatus.PendingIntent,
            AttemptCount: 0,
            CreatedAtUtc: now,
            UpdatedAtUtc: now
        );

        var intentResult = await _journal
            .RecordIntentBeforeCallAsync(intent, ct)
            .ConfigureAwait(false);
        if (intentResult.IsFailure)
        {
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.AccountMismatch,
                null,
                0,
                DiagnosticCode: intentResult.Error.Code
            );
        }

        var record = intentResult.Value;
        var effectiveSafety = record.Safety;
        switch (record.Status)
        {
            case ConnectorOperationExecutionStatus.Succeeded:
                return new ConnectorResilientExecutionResult(
                    ConnectorOperationOutcome.Succeeded,
                    record,
                    0,
                    DiagnosticCode: "Connector.IdempotentReplaySucceeded"
                );
            case ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation:
                return new ConnectorResilientExecutionResult(
                    ConnectorOperationOutcome.UnknownOutcome,
                    record,
                    0,
                    DiagnosticCode: "Connector.UnknownOutcomePendingReconciliation"
                );
            case ConnectorOperationExecutionStatus.FailedPermanent:
                return new ConnectorResilientExecutionResult(
                    ConnectorOperationOutcome.UnauthorizedBinding,
                    record,
                    0,
                    DiagnosticCode: "Connector.OperationPreviouslyFailedPermanent"
                );
            case ConnectorOperationExecutionStatus.PendingIntent
                when record.AttemptCount > 0
                    && effectiveSafety == ConnectorOperationSafety.UnknownEffectSensitiveWrite:
                var escalated = await _journal
                    .UpdateStateAsync(
                        context.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
                        record.AttemptCount,
                        record.LastFailureCategory,
                        "Connector.InterruptedSensitiveWriteNeedsReconciliation",
                        ct
                    )
                    .ConfigureAwait(false);
                return new ConnectorResilientExecutionResult(
                    ConnectorOperationOutcome.UnknownOutcome,
                    escalated,
                    0,
                    DiagnosticCode: "Connector.InterruptedSensitiveWriteNeedsReconciliation"
                );
        }

        if (
            !_circuitBreaker.TryBeginExecution(
                context.TenantId,
                context.ConnectionId,
                now,
                out var isHalfOpenProbe
            )
        )
        {
            LogCircuitOpen(_logger, context.TenantId, context.ConnectionId, normalizedOpKey);
            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.TransientFailure,
                record,
                0,
                CircuitBreakerTripped: true,
                DiagnosticCode: "Connector.CircuitBreakerOpen"
            );
        }

        var probeFinalized = false;
        try
        {
            var gateResult = await _preCallGate
                .AuthorizeAsync(adapter, context, ct)
                .ConfigureAwait(false);
            if (!gateResult.IsSuccess || gateResult.Value is null)
            {
                var blocked = await _journal
                    .UpdateStateAsync(
                        context.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.BlockedByPolicy,
                        record.AttemptCount,
                        ConnectionHealthFailureCategory.AuthRejected,
                        gateResult.Error.Code,
                        ct
                    )
                    .ConfigureAwait(false);

                return new ConnectorResilientExecutionResult(
                    gateResult.Outcome,
                    blocked,
                    0,
                    DiagnosticCode: gateResult.Error.Code
                );
            }

            var policy = options ?? new ConnectorExecutionPolicyOptions();
            var maxAttempts = Math.Clamp(policy.MaxAttempts, 1, AbsoluteMaxAttempts);
            var handle = gateResult.Value;

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                ct.ThrowIfCancellationRequested();

                // Re-authorize before retry attempts so handles/bindings expired or revoked
                // during backoff or Retry-After sleep are never dispatched stale.
                if (attempt > 1)
                {
                    var retryGateResult = await _preCallGate
                        .AuthorizeAsync(adapter, context, ct)
                        .ConfigureAwait(false);
                    if (!retryGateResult.IsSuccess || retryGateResult.Value is null)
                    {
                        var blockedRetry = await _journal
                            .UpdateStateAsync(
                                context.TenantId,
                                normalizedOpKey,
                                ConnectorOperationExecutionStatus.BlockedByPolicy,
                                attempt - 1,
                                ConnectionHealthFailureCategory.AuthRejected,
                                retryGateResult.Error.Code,
                                ct
                            )
                            .ConfigureAwait(false);

                        return new ConnectorResilientExecutionResult(
                            retryGateResult.Outcome,
                            blockedRetry,
                            attempt - 1,
                            DiagnosticCode: retryGateResult.Error.Code
                        );
                    }

                    handle = retryGateResult.Value;
                }

                // Record in-flight attempt BEFORE calling the provider so an interruption or
                // crash on attempt 1 of a sensitive write still guards against blind replay.
                record = await _journal
                    .UpdateStateAsync(
                        context.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.PendingIntent,
                        attempt,
                        record.LastFailureCategory,
                        null,
                        ct
                    )
                    .ConfigureAwait(false);

                var response = await InvokeRemoteSafelyAsync(
                        remoteCallAsync,
                        handle,
                        attempt,
                        effectiveSafety,
                        ct
                    )
                    .ConfigureAwait(false);
                var safeCode = InMemoryConnectorOperationJournal.SanitizeDiagnosticCode(
                    response.SanitizedDiagnosticCode
                );

                if (response.OutcomeKind == ConnectorRemoteCallOutcomeKind.Succeeded)
                {
                    _circuitBreaker.RecordSuccess(
                        context.TenantId,
                        context.ConnectionId,
                        _timeProvider.GetUtcNow()
                    );
                    probeFinalized = true;
                    var succeeded = await _journal
                        .UpdateStateAsync(
                            context.TenantId,
                            normalizedOpKey,
                            ConnectorOperationExecutionStatus.Succeeded,
                            attempt,
                            ConnectionHealthFailureCategory.None,
                            safeCode ?? "Connector.OperationSucceeded",
                            ct
                        )
                        .ConfigureAwait(false);

                    return new ConnectorResilientExecutionResult(
                        ConnectorOperationOutcome.Succeeded,
                        succeeded,
                        attempt,
                        DiagnosticCode: succeeded.SanitizedDiagnosticCode
                    );
                }

                if (response.OutcomeKind == ConnectorRemoteCallOutcomeKind.PermanentFailure)
                {
                    var permanent = await _journal
                        .UpdateStateAsync(
                            context.TenantId,
                            normalizedOpKey,
                            ConnectorOperationExecutionStatus.FailedPermanent,
                            attempt,
                            response.FailureCategory,
                            safeCode ?? "Connector.PermanentFailure",
                            ct
                        )
                        .ConfigureAwait(false);

                    LogPermanentFailure(
                        _logger,
                        context.TenantId,
                        context.ConnectionId,
                        normalizedOpKey,
                        permanent.SanitizedDiagnosticCode ?? "Connector.PermanentFailure"
                    );

                    return new ConnectorResilientExecutionResult(
                        MapPermanentOutcome(response),
                        permanent,
                        attempt,
                        DiagnosticCode: permanent.SanitizedDiagnosticCode
                    );
                }

                var requiresReconciliation =
                    effectiveSafety == ConnectorOperationSafety.UnknownEffectSensitiveWrite
                    || (
                        effectiveSafety == ConnectorOperationSafety.IdempotentWrite
                        && response.OutcomeKind
                            == ConnectorRemoteCallOutcomeKind.UncertainPostSendFailure
                    );

                var circuitTripped = _circuitBreaker.RecordTransientFailure(
                    context.TenantId,
                    context.ConnectionId,
                    policy.CircuitFailureThreshold,
                    policy.CircuitOpenDuration,
                    _timeProvider.GetUtcNow()
                );
                probeFinalized = true;

                if (requiresReconciliation)
                {
                    var unknownRecord = await _journal
                        .UpdateStateAsync(
                            context.TenantId,
                            normalizedOpKey,
                            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
                            attempt,
                            response.FailureCategory,
                            safeCode ?? "Connector.UnknownOutcomeRequiresReconciliation",
                            ct
                        )
                        .ConfigureAwait(false);

                    LogUnknownOutcome(
                        _logger,
                        context.TenantId,
                        context.ConnectionId,
                        normalizedOpKey,
                        attempt
                    );

                    return new ConnectorResilientExecutionResult(
                        ConnectorOperationOutcome.UnknownOutcome,
                        unknownRecord,
                        attempt,
                        CircuitBreakerTripped: circuitTripped,
                        DiagnosticCode: unknownRecord.SanitizedDiagnosticCode
                    );
                }

                if (attempt >= maxAttempts || circuitTripped)
                {
                    var exhausted = await _journal
                        .UpdateStateAsync(
                            context.TenantId,
                            normalizedOpKey,
                            ConnectorOperationExecutionStatus.FailedTransientExhausted,
                            attempt,
                            response.FailureCategory,
                            circuitTripped
                                ? "Connector.CircuitBreakerTripped"
                                : (safeCode ?? "Connector.TransientRetriesExhausted"),
                            ct
                        )
                        .ConfigureAwait(false);

                    return new ConnectorResilientExecutionResult(
                        ConnectorOperationOutcome.TransientFailure,
                        exhausted,
                        attempt,
                        CircuitBreakerTripped: circuitTripped,
                        DiagnosticCode: exhausted.SanitizedDiagnosticCode
                    );
                }

                var retryDelay = ComputeRetryDelay(
                    attempt,
                    response.RetryAfter,
                    policy,
                    _jitterSampler
                );
                LogRetryScheduled(
                    _logger,
                    context.TenantId,
                    context.ConnectionId,
                    normalizedOpKey,
                    attempt,
                    retryDelay.TotalMilliseconds
                );
                await _delayProvider.DelayAsync(retryDelay, ct).ConfigureAwait(false);
            }

            return new ConnectorResilientExecutionResult(
                ConnectorOperationOutcome.TransientFailure,
                record,
                maxAttempts,
                DiagnosticCode: "Connector.TransientRetriesExhausted"
            );
        }
        finally
        {
            if (isHalfOpenProbe && !probeFinalized)
            {
                _circuitBreaker.ReleaseHalfOpenProbe(context.TenantId, context.ConnectionId);
            }
        }
    }

    /// <inheritdoc />
    public async Task<ConnectorReconciliationResult> ReconcileAsync(
        IConnectorAdapter adapter,
        Guid tenantId,
        Guid actorPrincipalId,
        string operationKey,
        string contractVersion,
        string requiredCapability,
        string reconciliationPurpose,
        string correlationId,
        ConnectionStateSnapshot pinnedConnectionSnapshot,
        Func<ConnectorOperationRecord, IConnectorCredentialVaultHandle, CancellationToken, Task<ConnectorReconciliationStatus>> reconcileCallAsync,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(pinnedConnectionSnapshot);
        ArgumentNullException.ThrowIfNull(reconcileCallAsync);

        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(operationKey))
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.FailedPermanent,
                null,
                "Connector.ReconcileInvalidRequest"
            );
        }

        var normalizedOpKey = operationKey.Trim();
        using var lease = _journal.TryAcquireOperation(tenantId, normalizedOpKey);
        if (lease is null)
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.StillUnknown,
                null,
                "Connector.OperationInProgress"
            );
        }

        var record = await _journal.GetAsync(tenantId, normalizedOpKey, ct).ConfigureAwait(false);
        if (record is null)
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.FailedPermanent,
                null,
                "Connector.ReconcileOperationNotFound"
            );
        }

        if (record.Status == ConnectorOperationExecutionStatus.Succeeded)
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.ConfirmedSucceeded,
                record,
                "Connector.ReconcileAlreadySucceeded"
            );
        }

        if (
            pinnedConnectionSnapshot.TenantId != record.TenantId
            || pinnedConnectionSnapshot.ConnectionId != record.ConnectionId
            || !string.Equals(
                pinnedConnectionSnapshot.ProviderKey,
                record.ProviderKey,
                StringComparison.OrdinalIgnoreCase
            )
            || !string.Equals(
                pinnedConnectionSnapshot.ExternalAccountId,
                record.ExternalAccountId,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.FailedPermanent,
                record,
                "Connector.ReconcilePinnedIdentityMismatch"
            );
        }

        // In-flight reconciliation remains allowed even when a connection is Paused (CON-DEC-06).
        var readiness = _lifecycleCoordinator.EvaluateOperationReadiness(
            pinnedConnectionSnapshot,
            ConnectionOperationKind.InFlightReconciliation,
            _timeProvider.GetUtcNow()
        );
        if (!readiness.IsAllowed)
        {
            return new ConnectorReconciliationResult(
                ConnectorReconciliationStatus.FailedPermanent,
                record,
                readiness.DiagnosticCode
            );
        }

        var pinnedContext = new ConnectorOperationContext(
            TenantId: record.TenantId,
            ConnectionId: record.ConnectionId,
            ProviderKey: record.ProviderKey,
            ExternalAccountId: record.ExternalAccountId,
            ContractVersion: contractVersion,
            RequiredCapability: requiredCapability,
            Purpose: reconciliationPurpose,
            ActorPrincipalId: actorPrincipalId,
            CorrelationId: correlationId,
            ExpectedPriorExternalAccountId: record.ExternalAccountId
        );

        var gateResult = await _preCallGate
            .AuthorizeAsync(adapter, pinnedContext, ct)
            .ConfigureAwait(false);
        if (!gateResult.IsSuccess || gateResult.Value is null)
        {
            var mappedStatus =
                gateResult.Outcome == ConnectorOperationOutcome.TransientFailure
                    ? ConnectorReconciliationStatus.StillUnknown
                    : ConnectorReconciliationStatus.FailedPermanent;
            return new ConnectorReconciliationResult(
                mappedStatus,
                record,
                gateResult.Error.Code
            );
        }

        var reconciledStatus = await reconcileCallAsync(record, gateResult.Value, ct)
            .ConfigureAwait(false);

        ConnectorOperationRecord updatedRecord;
        string code;
        switch (reconciledStatus)
        {
            case ConnectorReconciliationStatus.ConfirmedSucceeded:
                _circuitBreaker.RecordSuccess(
                    record.TenantId,
                    record.ConnectionId,
                    _timeProvider.GetUtcNow()
                );
                code = "Connector.ReconciledConfirmedSucceeded";
                updatedRecord = await _journal
                    .UpdateStateAsync(
                        record.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.Succeeded,
                        record.AttemptCount,
                        ConnectionHealthFailureCategory.None,
                        code,
                        ct
                    )
                    .ConfigureAwait(false);
                break;

            case ConnectorReconciliationStatus.ConfirmedNotApplied:
                _circuitBreaker.RecordSuccess(
                    record.TenantId,
                    record.ConnectionId,
                    _timeProvider.GetUtcNow()
                );
                code = "Connector.ReconciledConfirmedNotApplied";
                updatedRecord = await _journal
                    .UpdateStateAsync(
                        record.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.ReconciledNotApplied,
                        record.AttemptCount,
                        ConnectionHealthFailureCategory.None,
                        code,
                        ct
                    )
                    .ConfigureAwait(false);
                break;

            case ConnectorReconciliationStatus.FailedPermanent:
                code = "Connector.ReconciledFailedPermanent";
                updatedRecord = await _journal
                    .UpdateStateAsync(
                        record.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.FailedPermanent,
                        record.AttemptCount,
                        record.LastFailureCategory,
                        code,
                        ct
                    )
                    .ConfigureAwait(false);
                break;

            default:
                code = "Connector.ReconciledStillUnknown";
                updatedRecord = await _journal
                    .UpdateStateAsync(
                        record.TenantId,
                        normalizedOpKey,
                        ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
                        record.AttemptCount,
                        record.LastFailureCategory,
                        code,
                        ct
                    )
                    .ConfigureAwait(false);
                break;
        }

        return new ConnectorReconciliationResult(reconciledStatus, updatedRecord, code);
    }

    internal static TimeSpan ComputeRetryDelay(
        int attemptNumber,
        TimeSpan? retryAfter,
        ConnectorExecutionPolicyOptions policy,
        Func<double> jitterSampler
    )
    {
        var baseMs = Math.Max(0.0, policy.BaseDelay.TotalMilliseconds);
        var maxBackoff = policy.MaxBackoffDelay > TimeSpan.Zero
            ? policy.MaxBackoffDelay
            : TimeSpan.FromSeconds(15);
        var maxRetryAfter = policy.MaxRetryAfter > TimeSpan.Zero
            ? (policy.MaxRetryAfter <= AbsoluteMaxRetryAfter ? policy.MaxRetryAfter : AbsoluteMaxRetryAfter)
            : AbsoluteMaxRetryAfter;

        var exponent = Math.Clamp(attemptNumber - 1, 0, 10);
        var expMs = Math.Min(maxBackoff.TotalMilliseconds, baseMs * Math.Pow(2.0, exponent));
        var jitterFraction = Math.Clamp(policy.MaxJitterFraction, 0.0, 0.5);
        var sample = Math.Clamp(jitterSampler(), 0.0, 1.0);
        var jitteredMs = Math.Min(
            maxBackoff.TotalMilliseconds,
            expMs * (1.0 + jitterFraction * sample)
        );

        var delay = TimeSpan.FromMilliseconds(jitteredMs);
        if (retryAfter is TimeSpan explicitRetryAfter && explicitRetryAfter > TimeSpan.Zero)
        {
            var clampedRetryAfter =
                explicitRetryAfter > maxRetryAfter ? maxRetryAfter : explicitRetryAfter;
            if (clampedRetryAfter > delay)
                delay = clampedRetryAfter;
        }

        return delay > maxRetryAfter ? maxRetryAfter : delay;
    }

    private static async Task<ConnectorRemoteCallResponse> InvokeRemoteSafelyAsync(
        Func<IConnectorCredentialVaultHandle, int, CancellationToken, Task<ConnectorRemoteCallResponse>> remoteCallAsync,
        IConnectorCredentialVaultHandle handle,
        int attempt,
        ConnectorOperationSafety safety,
        CancellationToken ct
    )
    {
        try
        {
            return await remoteCallAsync(handle, attempt, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new ConnectorRemoteCallResponse(
                ConnectorRemoteCallOutcomeKind.UncertainPostSendFailure,
                FailureCategory: ConnectionHealthFailureCategory.Timeout,
                SanitizedDiagnosticCode: "Connector.RemoteCallTimeout"
            );
        }
        catch (TimeoutException)
        {
            return new ConnectorRemoteCallResponse(
                ConnectorRemoteCallOutcomeKind.UncertainPostSendFailure,
                FailureCategory: ConnectionHealthFailureCategory.Timeout,
                SanitizedDiagnosticCode: "Connector.RemoteCallTimeout"
            );
        }
        catch (HttpRequestException)
        {
            return new ConnectorRemoteCallResponse(
                safety == ConnectorOperationSafety.SafeRead
                    ? ConnectorRemoteCallOutcomeKind.TransientRetryable
                    : ConnectorRemoteCallOutcomeKind.UncertainPostSendFailure,
                FailureCategory: ConnectionHealthFailureCategory.NetworkError,
                SanitizedDiagnosticCode: "Connector.RemoteTransportError"
            );
        }
    }

    private static string? ValidateContextMatchesSnapshot(
        ConnectorOperationContext context,
        ConnectionStateSnapshot snapshot
    )
    {
        if (context.TenantId == Guid.Empty || context.TenantId != snapshot.TenantId)
            return "Connector.TenantSnapshotMismatch";
        if (context.ConnectionId == Guid.Empty || context.ConnectionId != snapshot.ConnectionId)
            return "Connector.ConnectionSnapshotMismatch";
        if (!string.Equals(context.ProviderKey, snapshot.ProviderKey, StringComparison.OrdinalIgnoreCase))
            return "Connector.ProviderSnapshotMismatch";
        if (
            !string.Equals(
                context.ExternalAccountId,
                snapshot.ExternalAccountId,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return "Connector.AccountSnapshotMismatch";
        }

        return null;
    }

    private static ConnectorOperationOutcome MapPermanentOutcome(ConnectorRemoteCallResponse response) =>
        response.FailureCategory switch
        {
            ConnectionHealthFailureCategory.AuthRejected => ConnectorOperationOutcome.UnauthorizedBinding,
            ConnectionHealthFailureCategory.EgressPolicyViolation => ConnectorOperationOutcome.UnauthorizedBinding,
            _ when response.HttpStatusCode is 401 or 403 => ConnectorOperationOutcome.UnauthorizedBinding,
            _ => ConnectorOperationOutcome.UnsupportedCapability,
        };

    [LoggerMessage(
        EventId = 6104,
        Level = LogLevel.Warning,
        Message = "Connector circuit breaker open for tenant {TenantId}, connection {ConnectionId}, operation {OperationKey}."
    )]
    private static partial void LogCircuitOpen(
        ILogger logger,
        Guid tenantId,
        Guid connectionId,
        string operationKey
    );

    [LoggerMessage(
        EventId = 6105,
        Level = LogLevel.Warning,
        Message = "Connector permanent failure for tenant {TenantId}, connection {ConnectionId}, operation {OperationKey}: {DiagnosticCode}."
    )]
    private static partial void LogPermanentFailure(
        ILogger logger,
        Guid tenantId,
        Guid connectionId,
        string operationKey,
        string diagnosticCode
    );

    [LoggerMessage(
        EventId = 6106,
        Level = LogLevel.Warning,
        Message = "Connector uncertain outcome requires reconciliation for tenant {TenantId}, connection {ConnectionId}, operation {OperationKey} after attempt {Attempt}."
    )]
    private static partial void LogUnknownOutcome(
        ILogger logger,
        Guid tenantId,
        Guid connectionId,
        string operationKey,
        int attempt
    );

    [LoggerMessage(
        EventId = 6107,
        Level = LogLevel.Debug,
        Message = "Scheduled connector retry for tenant {TenantId}, connection {ConnectionId}, operation {OperationKey} after attempt {Attempt} in {DelayMs} ms."
    )]
    private static partial void LogRetryScheduled(
        ILogger logger,
        Guid tenantId,
        Guid connectionId,
        string operationKey,
        int attempt,
        double delayMs
    );
}
