using Core.Application.Abstractions;
using Core.Application.Abstractions.Connections;
using Core.Application.Services.Connections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Connections;

public sealed class ConnectorResilienceAndRecoveryTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-aaaa-1111-aaaa-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-bbbb-2222-bbbb-222222222222");
    private static readonly Guid Conn1 = Guid.Parse("aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa");
    private static readonly Guid Conn2 = Guid.Parse("bbbbbbbb-2222-2222-2222-bbbbbbbbbbbb");
    private static readonly Guid ActorId = Guid.Parse("cccccccc-3333-3333-3333-cccccccccccc");
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsyncIdempotentWriteRetriesTransientFailuresUpToUnifiedMaxAttempts()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var delayProvider = new RecordingDelayProvider();
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var sut = CreateExecutor(
            Conn1,
            TenantA,
            "acct_1",
            timeProvider,
            journal,
            delayProvider: delayProvider
        );

        var attempts = 0;
        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-charge-1",
            "idemp-charge-1",
            ConnectorOperationSafety.IdempotentWrite,
            (_, attempt, _) =>
            {
                attempts++;
                return Task.FromResult(
                    attempt < 3
                        ? new ConnectorRemoteCallResponse(
                            ConnectorRemoteCallOutcomeKind.TransientRetryable,
                            HttpStatusCode: 503,
                            FailureCategory: ConnectionHealthFailureCategory.ProviderUnavailable,
                            SanitizedDiagnosticCode: "Stripe.503"
                        )
                        : new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded, 200)
                );
            },
            new ConnectorExecutionPolicyOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.FromMilliseconds(100),
            }
        );

        Assert.True(result.IsSucceeded);
        Assert.Equal(3, attempts);
        Assert.Equal(3, result.AttemptsUsed);
        Assert.Equal(2, delayProvider.RecordedDelays.Count);
        Assert.True(delayProvider.RecordedDelays[1] >= delayProvider.RecordedDelays[0]);
        Assert.Equal(ConnectorOperationExecutionStatus.Succeeded, result.OperationRecord!.Status);
        Assert.Equal("idemp-charge-1", result.OperationRecord.IdempotencyKey);
    }

    [Fact]
    public async Task ExecuteAsyncClampsExcessiveRetryAfterHeaderToPolicyCeiling()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var delayProvider = new RecordingDelayProvider();
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", timeProvider, delayProvider: delayProvider);

        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-rate-limited",
            "idemp-rate-limited",
            ConnectorOperationSafety.IdempotentWrite,
            (_, attempt, _) =>
                Task.FromResult(
                    attempt == 1
                        ? new ConnectorRemoteCallResponse(
                            ConnectorRemoteCallOutcomeKind.TransientRetryable,
                            HttpStatusCode: 429,
                            RetryAfter: TimeSpan.FromHours(12),
                            FailureCategory: ConnectionHealthFailureCategory.RateLimited
                        )
                        : new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded, 200)
                ),
            new ConnectorExecutionPolicyOptions
            {
                MaxAttempts = 2,
                BaseDelay = TimeSpan.FromMilliseconds(50),
                MaxRetryAfter = TimeSpan.FromSeconds(15),
            }
        );

        Assert.True(result.IsSucceeded);
        Assert.Single(delayProvider.RecordedDelays);
        Assert.Equal(TimeSpan.FromSeconds(15), delayProvider.RecordedDelays[0]);
    }

    [Fact]
    public async Task ExecuteAsyncUnknownEffectSensitiveWriteStopsImmediatelyAndReconcilesSamePinnedAccountEvenWhenPaused()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var delayProvider = new RecordingDelayProvider();
        var sut = CreateExecutor(
            Conn1,
            TenantA,
            "acct_pinned",
            timeProvider,
            journal,
            delayProvider: delayProvider
        );

        var sendCount = 0;
        var initial = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_pinned", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_pinned"),
            "op-sensitive-1",
            "idemp-sensitive-1",
            ConnectorOperationSafety.UnknownEffectSensitiveWrite,
            (_, _, _) =>
            {
                sendCount++;
                throw new TimeoutException("Socket read timed out after sending body");
            },
            new ConnectorExecutionPolicyOptions { MaxAttempts = 5 }
        );

        Assert.False(initial.IsSucceeded);
        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, initial.Outcome);
        Assert.Equal(1, sendCount);
        Assert.Empty(delayProvider.RecordedDelays);
        Assert.Equal(
            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
            initial.OperationRecord!.Status
        );

        // Blind re-execution must NOT trigger a second write attempt
        var blindRetry = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_pinned", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_pinned"),
            "op-sensitive-1",
            "idemp-sensitive-1",
            ConnectorOperationSafety.UnknownEffectSensitiveWrite,
            (_, _, _) =>
            {
                sendCount++;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );

        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, blindRetry.Outcome);
        Assert.Equal("Connector.UnknownOutcomePendingReconciliation", blindRetry.DiagnosticCode);
        Assert.Equal(1, sendCount);

        // Reconcile against wrong account fails closed
        var wrongSnapshot = Snapshot(TenantA, Conn1, "acct_other_merchant");
        var wrongReconcile = await sut.ReconcileAsync(
            new TestAdapter(),
            TenantA,
            ActorId,
            "op-sensitive-1",
            "1.0.0",
            "payments.reconcile",
            "payments.reconcile",
            "corr-rec-wrong",
            wrongSnapshot,
            (_, _, _) => Task.FromResult(ConnectorReconciliationStatus.ConfirmedSucceeded)
        );
        Assert.Equal(ConnectorReconciliationStatus.FailedPermanent, wrongReconcile.Status);
        Assert.Equal("Connector.ReconcilePinnedIdentityMismatch", wrongReconcile.DiagnosticCode);

        // Reconcile against exact pinned account succeeds EVEN WHILE connection is Paused
        var pausedPinnedSnapshot = Snapshot(
            TenantA,
            Conn1,
            "acct_pinned",
            lifecycle: ConnectionLifecycleState.Paused
        );
        string? observedPinnedAccount = null;
        string? observedIdempKey = null;
        var reconciled = await sut.ReconcileAsync(
            new TestAdapter(),
            TenantA,
            ActorId,
            "op-sensitive-1",
            "1.0.0",
            "payments.reconcile",
            "payments.reconcile",
            "corr-rec-ok",
            pausedPinnedSnapshot,
            (record, handle, _) =>
            {
                observedPinnedAccount = handle.ExternalAccountId;
                observedIdempKey = record.IdempotencyKey;
                return Task.FromResult(ConnectorReconciliationStatus.ConfirmedSucceeded);
            }
        );

        Assert.Equal(ConnectorReconciliationStatus.ConfirmedSucceeded, reconciled.Status);
        Assert.Equal("acct_pinned", observedPinnedAccount);
        Assert.Equal("idemp-sensitive-1", observedIdempKey);
        Assert.Equal(ConnectorOperationExecutionStatus.Succeeded, reconciled.OperationRecord!.Status);
        Assert.Equal(1, sendCount);
    }

    [Fact]
    public async Task ExecuteAsyncIdempotentWriteWithUncertainPostSendStopsForReconciliation()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", timeProvider, journal);

        var attempts = 0;
        var uncertain = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-uncertain-idemp",
            "idemp-uncertain",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                attempts++;
                return Task.FromResult(
                    new ConnectorRemoteCallResponse(
                        ConnectorRemoteCallOutcomeKind.UncertainPostSendFailure,
                        FailureCategory: ConnectionHealthFailureCategory.NetworkError
                    )
                );
            },
            new ConnectorExecutionPolicyOptions { MaxAttempts = 4 }
        );

        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, uncertain.Outcome);
        Assert.Equal(1, attempts);

        var notApplied = await sut.ReconcileAsync(
            new TestAdapter(),
            TenantA,
            ActorId,
            "op-uncertain-idemp",
            "1.0.0",
            "payments.reconcile",
            "payments.reconcile",
            "corr-rec-2",
            Snapshot(TenantA, Conn1, "acct_1"),
            (_, _, _) => Task.FromResult(ConnectorReconciliationStatus.ConfirmedNotApplied)
        );

        Assert.Equal(ConnectorReconciliationStatus.ConfirmedNotApplied, notApplied.Status);
        Assert.Equal(
            ConnectorOperationExecutionStatus.ReconciledNotApplied,
            notApplied.OperationRecord!.Status
        );
    }

    [Fact]
    public async Task ExecuteAsyncIdempotentWriteWithoutIdempotencyKeyFailsClosed()
    {
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", new MutableTimeProvider(BaseNow));
        var called = false;

        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-no-idemp",
            idempotencyKey: " ",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                called = true;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );

        Assert.False(result.IsSucceeded);
        Assert.False(called);
        Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, result.Outcome);
        Assert.Equal("Connector.IdempotencyKeyRequired", result.DiagnosticCode);
    }

    [Fact]
    public async Task ExecuteAsyncPermanent4xxOrAuthFailureStopsImmediatelyWithZeroRetries()
    {
        var delayProvider = new RecordingDelayProvider();
        var journal = new InMemoryConnectorOperationJournal();
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", new MutableTimeProvider(BaseNow), journal, delayProvider: delayProvider);

        var attempts = 0;
        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-perm-401",
            "idemp-401",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                attempts++;
                return Task.FromResult(
                    new ConnectorRemoteCallResponse(
                        ConnectorRemoteCallOutcomeKind.PermanentFailure,
                        HttpStatusCode: 401,
                        FailureCategory: ConnectionHealthFailureCategory.AuthRejected,
                        SanitizedDiagnosticCode: "Stripe.AuthRejected"
                    )
                );
            },
            new ConnectorExecutionPolicyOptions { MaxAttempts = 5 }
        );

        Assert.False(result.IsSucceeded);
        Assert.Equal(1, attempts);
        Assert.Empty(delayProvider.RecordedDelays);
        Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, result.Outcome);
        Assert.Equal(ConnectorOperationExecutionStatus.FailedPermanent, result.OperationRecord!.Status);
    }

    [Fact]
    public async Task ExecuteAsyncCircuitBreakerIsolatesPerTenantConnectionAndRecoversHalfOpen()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var breaker = new InMemoryConnectorCircuitBreakerRegistry();
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var sut = CreateMultiConnectionExecutor(
            [
                Binding(Conn1, TenantA, "acct_a1"),
                Binding(Conn2, TenantA, "acct_a2"),
                Binding(Conn1, TenantB, "acct_b1"),
            ],
            timeProvider,
            journal,
            breaker
        );
        var policy = new ConnectorExecutionPolicyOptions
        {
            MaxAttempts = 1,
            CircuitFailureThreshold = 2,
            CircuitOpenDuration = TimeSpan.FromSeconds(30),
        };

        // Two consecutive transient failures trip ONLY (TenantA, Conn1)
        await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-cb-1",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.TransientRetryable, 503)),
            policy
        );
        var trip = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-cb-2",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.TransientRetryable, 503)),
            policy
        );
        Assert.True(trip.CircuitBreakerTripped);

        // Next call on (TenantA, Conn1) fails fast before hitting remote call
        var blockedCalls = 0;
        var fastFail = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-cb-3",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) =>
            {
                blockedCalls++;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            },
            policy
        );
        Assert.Equal(0, blockedCalls);
        Assert.True(fastFail.CircuitBreakerTripped);
        Assert.Equal("Connector.CircuitBreakerOpen", fastFail.DiagnosticCode);

        // Sibling (TenantA, Conn2) and (TenantB, Conn1) stay open for business
        var siblingResult = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn2, "acct_a2", "payments.read"),
            Snapshot(TenantA, Conn2, "acct_a2"),
            "op-cb-sibling",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)),
            policy
        );
        var crossTenantResult = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantB, Conn1, "acct_b1", "payments.read"),
            Snapshot(TenantB, Conn1, "acct_b1"),
            "op-cb-tenantb",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)),
            policy
        );
        Assert.True(siblingResult.IsSucceeded);
        Assert.True(crossTenantResult.IsSucceeded);

        // Advance past cooldown -> half-open probe succeeds and closes circuit
        timeProvider.Advance(TimeSpan.FromSeconds(31));
        var recovered = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-cb-4",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)),
            policy
        );
        Assert.True(recovered.IsSucceeded);
    }

    [Fact]
    public async Task ExecuteAsyncPersistsIntentBeforeRemoteCallAndRedactsSecretDiagnostics()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var logger = Substitute.For<ILogger<ConnectorResilientExecutor>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", timeProvider, journal, logger: logger);
        ConnectorOperationRecord? preCallObserved = null;
        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-intent-check",
            "idemp-intent-check",
            ConnectorOperationSafety.IdempotentWrite,
            async (_, _, ct) =>
            {
                preCallObserved = await journal.GetAsync(TenantA, "op-intent-check", ct);
                return new ConnectorRemoteCallResponse(
                    ConnectorRemoteCallOutcomeKind.PermanentFailure,
                    HttpStatusCode: 400,
                    SanitizedDiagnosticCode: "Bearer sk_live_12345?token=abc"
                );
            }
        );

        Assert.NotNull(preCallObserved);
        Assert.Equal(ConnectorOperationExecutionStatus.PendingIntent, preCallObserved.Status);
        Assert.Equal(1, preCallObserved.AttemptCount);
        Assert.Equal(Conn1, preCallObserved.ConnectionId);
        Assert.Equal("acct_1", preCallObserved.ExternalAccountId);

        Assert.Equal("Connector.RedactedDiagnosticCode", result.DiagnosticCode);
        Assert.Equal("Connector.RedactedDiagnosticCode", result.OperationRecord!.SanitizedDiagnosticCode);
        Assert.DoesNotContain("sk_live_", result.OperationRecord.ToString(), StringComparison.Ordinal);

        var logged = Assert.Single(logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log"));
        var message = logged.GetArguments()[2]?.ToString();
        Assert.DoesNotContain("op-intent-check", message, StringComparison.Ordinal);
        Assert.DoesNotContain("op-intent-check", result.OperationRecord.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("sk_live_", message, StringComparison.Ordinal);

        var invalidDiagnostic = await journal.UpdateStateAsync(
            TenantA,
            "op-intent-check",
            ConnectorOperationExecutionStatus.FailedPermanent,
            1,
            diagnosticCode: "provider\r\nuser@example.invalid"
        );
        Assert.Equal("Connector.RedactedDiagnosticCode", invalidDiagnostic.SanitizedDiagnosticCode);

        var sanitizedJournal = new InMemoryConnectorOperationJournal(timeProvider);
        var recordWithScripeSecret = await sanitizedJournal.RecordIntentBeforeCallAsync(
            new ConnectorOperationRecord(
                TenantA,
                "stripe",
                Conn1,
                "acct_1",
                "op-secret-diag",
                null,
                ConnectorOperationSafety.SafeRead,
                ConnectorOperationExecutionStatus.PendingIntent,
                0,
                BaseNow,
                BaseNow,
                SanitizedDiagnosticCode: "sc_live_forbidden_key"
            )
        );
        Assert.True(recordWithScripeSecret.IsSuccess);
        Assert.Equal(
            "Connector.RedactedDiagnosticCode",
            recordWithScripeSecret.Value.SanitizedDiagnosticCode
        );
    }

    [Fact]
    public void HalfOpenProbeRejectsStaleCompletionsAndReleases()
    {
        var breaker = new InMemoryConnectorCircuitBreakerRegistry();
        var cooldown = TimeSpan.FromSeconds(10);
        var first = BaseNow + cooldown;
        var second = first + cooldown;

        Assert.True(breaker.TryBeginExecution(TenantA, Conn1, BaseNow, out var normal));
        Assert.Null(normal);
        Assert.True(breaker.RecordTransientFailure(TenantA, Conn1, 1, cooldown, BaseNow));
        Assert.True(breaker.IsExecutionAllowed(TenantA, Conn1, first));
        Assert.True(breaker.TryBeginExecution(TenantA, Conn1, first, out var probeA));
        Assert.NotNull(probeA);

        // A late result from a normal request must not close or release the active probe.
        breaker.RecordSuccess(TenantA, Conn1, first, normal);
        Assert.True(breaker.RecordTransientFailure(TenantA, Conn1, 1, cooldown, first, normal));
        Assert.False(breaker.TryBeginExecution(TenantA, Conn1, second, out _));

        Assert.True(breaker.RecordTransientFailure(TenantA, Conn1, 1, cooldown, first, probeA));
        Assert.False(breaker.TryBeginExecution(TenantA, Conn1, first, out _));
        Assert.True(breaker.TryBeginExecution(TenantA, Conn1, second, out var probeB));
        Assert.NotNull(probeB);
        Assert.NotEqual(probeA, probeB);

        breaker.ReleaseHalfOpenProbe(TenantA, Conn1, probeA.Value);
        breaker.RecordSuccess(TenantA, Conn1, second, probeA);
        Assert.True(breaker.RecordTransientFailure(TenantA, Conn1, 1, cooldown, second, probeA));
        Assert.False(breaker.TryBeginExecution(TenantA, Conn1, second + cooldown, out _));

        breaker.RecordSuccess(TenantA, Conn1, second + cooldown, probeB);
        Assert.True(breaker.TryBeginExecution(TenantA, Conn1, second + cooldown, out var closed));
        Assert.Null(closed);
    }

    [Fact]
    public async Task InterruptedIdempotentWriteRequiresReconciliationAndSurvivesBindingOutage()
    {
        var clock = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(clock);
        var sut = CreateExecutor(Conn1, TenantA, "acct_A", clock, journal);
        var snapshot = Snapshot(TenantA, Conn1, "acct_A");
        using var source = new CancellationTokenSource();
        var calls = 0;

        Task<ConnectorResilientExecutionResult> Dispatch(CancellationToken ct) =>
            sut.ExecuteAsync(
                new TestAdapter(),
                Context(TenantA, Conn1, "acct_A", "payments.charge"),
                snapshot,
                "interrupted-write",
                "request-1",
                ConnectorOperationSafety.IdempotentWrite,
                (_, _, token) =>
                {
                    calls++;
                    source.Cancel();
                    token.ThrowIfCancellationRequested();
                    return Task.FromResult(
                        new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)
                    );
                },
                ct: ct
            );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Dispatch(source.Token));
        var replay = await Dispatch(CancellationToken.None);
        Assert.Equal(1, calls);
        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, replay.Outcome);
        Assert.Equal(
            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
            replay.OperationRecord!.Status
        );

        var reconciliations = 0;
        Task<ConnectorReconciliationResult> Reconcile(
            ConnectorResilientExecutor executor,
            ConnectionStateSnapshot pinned
        ) =>
            executor.ReconcileAsync(
                new TestAdapter(),
                TenantA,
                ActorId,
                "interrupted-write",
                "1.0.0",
                "payments.reconcile",
                "payments.reconcile",
                "corr-recovery",
                pinned,
                (_, _, _) =>
                {
                    reconciliations++;
                    return Task.FromResult(ConnectorReconciliationStatus.ConfirmedSucceeded);
                }
            );

        var offline = CreateMultiConnectionExecutor(
            [Binding(Conn1, TenantA, "acct_A") with { IsVerified = false }],
            clock,
            journal
        );
        var unavailable = await Reconcile(offline, snapshot);
        Assert.Equal(ConnectorReconciliationStatus.StillUnknown, unavailable.Status);
        Assert.Equal("Connector.BindingUnavailable", unavailable.DiagnosticCode);
        Assert.Equal(
            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
            unavailable.OperationRecord!.Status
        );
        Assert.Equal(0, reconciliations);

        var recovered = await Reconcile(sut, snapshot);
        Assert.Equal(ConnectorReconciliationStatus.ConfirmedSucceeded, recovered.Status);
        var wrongAccount = await Reconcile(sut, Snapshot(TenantA, Conn1, "acct_a"));
        Assert.Equal("Connector.ReconcilePinnedIdentityMismatch", wrongAccount.DiagnosticCode);
        Assert.Equal(1, reconciliations);
    }

    [Theory]
    [InlineData("acct_a")]
    [InlineData("acct_A ")]
    public async Task ExecutionRejectsNonExactSnapshotAccount(string snapshotAccount)
    {
        var clock = new MutableTimeProvider(BaseNow);
        var sut = CreateExecutor(Conn1, TenantA, "acct_A", clock);
        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_A", "payments.read"),
            Snapshot(TenantA, Conn1, snapshotAccount),
            "account-mismatch",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => throw new InvalidOperationException("Unexpected dispatch")
        );
        Assert.Equal("Connector.AccountSnapshotMismatch", result.DiagnosticCode);
    }

    [Fact]
    public async Task ExecuteAsyncHalfOpenProbePermanentOrCancelledFailureReleasesProbeSlotWithoutDeadlock()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var breaker = new InMemoryConnectorCircuitBreakerRegistry();
        var sut = CreateMultiConnectionExecutor(
            [Binding(Conn1, TenantA, "acct_a1")],
            timeProvider,
            breaker: breaker
        );
        var policy = new ConnectorExecutionPolicyOptions
        {
            MaxAttempts = 1,
            CircuitFailureThreshold = 1,
            CircuitOpenDuration = TimeSpan.FromSeconds(30),
        };

        // Trip breaker
        var tripped = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-ho-trip",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.TransientRetryable, 503)),
            policy
        );
        Assert.True(tripped.CircuitBreakerTripped);

        // Advance past cooldown: half-open probe fails permanently (HTTP 400) -> slot MUST release
        timeProvider.Advance(TimeSpan.FromSeconds(31));
        var permanentProbe = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-ho-perm",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.PermanentFailure, 400)),
            policy
        );
        Assert.Equal(ConnectorOperationOutcome.UnsupportedCapability, permanentProbe.Outcome);

        // Half-open probe canceled by caller -> slot MUST also release
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sut.ExecuteAsync(
                new TestAdapter(),
                Context(TenantA, Conn1, "acct_a1", "payments.read"),
                Snapshot(TenantA, Conn1, "acct_a1"),
                "op-ho-cancel",
                null,
                ConnectorOperationSafety.SafeRead,
                (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)),
                policy,
                cts.Token
            )
        );

        // Next valid caller acquires half-open slot and recovers circuit cleanly
        var recovered = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_a1", "payments.read"),
            Snapshot(TenantA, Conn1, "acct_a1"),
            "op-ho-recover",
            null,
            ConnectorOperationSafety.SafeRead,
            (_, _, _) => Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded)),
            policy
        );
        Assert.True(recovered.IsSucceeded);
    }

    [Fact]
    public async Task ExecuteAsyncHttpClientTaskCanceledTimeoutAndInterruptedAttempt1TriggerSensitiveReconciliation()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(timeProvider);
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", timeProvider, journal);

        // 1. HttpClient timeout throws TaskCanceledException when caller ct is NOT cancelled
        var timeoutCalls = 0;
        var timedOut = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-httpclient-timeout",
            "idemp-tce",
            ConnectorOperationSafety.UnknownEffectSensitiveWrite,
            (_, _, _) =>
            {
                timeoutCalls++;
                throw new TaskCanceledException("HttpClient.Timeout elapsed");
            },
            new ConnectorExecutionPolicyOptions { MaxAttempts = 4 },
            CancellationToken.None
        );

        Assert.Equal(1, timeoutCalls);
        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, timedOut.Outcome);
        Assert.Equal(
            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
            timedOut.OperationRecord!.Status
        );

        // 2. Crash/interruption mid-attempt 1 leaves AttemptCount=1 in journal before dispatch
        var sensitiveCalls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.ExecuteAsync(
                new TestAdapter(),
                Context(TenantA, Conn1, "acct_1", "payments.charge"),
                Snapshot(TenantA, Conn1, "acct_1"),
                "op-crash-mid-call",
                "idemp-crash",
                ConnectorOperationSafety.UnknownEffectSensitiveWrite,
                (_, _, _) =>
                {
                    sensitiveCalls++;
                    throw new InvalidOperationException("Worker crashed after sending TCP frame");
                }
            )
        );

        var replayAfterCrash = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-crash-mid-call",
            "idemp-crash",
            ConnectorOperationSafety.UnknownEffectSensitiveWrite,
            (_, _, _) =>
            {
                sensitiveCalls++;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );

        Assert.Equal(1, sensitiveCalls);
        Assert.Equal(ConnectorOperationOutcome.UnknownOutcome, replayAfterCrash.Outcome);
        Assert.Equal("Connector.InterruptedSensitiveWriteNeedsReconciliation", replayAfterCrash.DiagnosticCode);
        Assert.Equal(
            ConnectorOperationExecutionStatus.UnknownOutcomeRequiresReconciliation,
            replayAfterCrash.OperationRecord!.Status
        );

        // 3. Operation safety downgrade on replay is rejected fail-closed
        var safetyDowngrade = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-crash-mid-call",
            "idemp-crash",
            ConnectorOperationSafety.SafeRead,
            (_, _, _) =>
            {
                sensitiveCalls++;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );
        Assert.Equal(1, sensitiveCalls);
        Assert.Equal(ConnectorOperationOutcome.AccountMismatch, safetyDowngrade.Outcome);
        Assert.Equal("Connector.OperationIdentityMismatch", safetyDowngrade.DiagnosticCode);
    }

    [Fact]
    public async Task ExecuteAsyncRetryReauthorizesAfterBackoffAndBlocksIfBindingRevokedMidDelay()
    {
        var timeProvider = new MutableTimeProvider(BaseNow);
        var bindings = new List<ConnectionBindingDescriptor> { Binding(Conn1, TenantA, "acct_1") };
        var delayProvider = new AdvancingDelayProvider(timeProvider, bindings, revokeDuringDelay: true);
        var sut = CreateMultiConnectionExecutor(bindings, timeProvider, delayProvider: delayProvider);

        var attempts = 0;
        var result = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "op-revoke-mid-backoff",
            "idemp-revoke-mid-backoff",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                attempts++;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.TransientRetryable, 503));
            },
            new ConnectorExecutionPolicyOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.FromSeconds(5),
            }
        );

        Assert.Equal(1, attempts);
        Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, result.Outcome);
        Assert.Equal(ConnectorOperationExecutionStatus.BlockedByPolicy, result.OperationRecord!.Status);
    }

    [Fact]
    public async Task ExecuteAsyncPausedOrReauthRequiredBlocksNewOutboundBeforeGateOrRemoteCall()
    {
        var sut = CreateExecutor(Conn1, TenantA, "acct_1", new MutableTimeProvider(BaseNow));
        var called = false;

        var pausedResult = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1", lifecycle: ConnectionLifecycleState.Paused),
            "op-paused",
            "idemp-paused",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                called = true;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );

        var reauthResult = await sut.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1", auth: ConnectionAuthState.ReauthRequired),
            "op-reauth",
            "idemp-reauth",
            ConnectorOperationSafety.IdempotentWrite,
            (_, _, _) =>
            {
                called = true;
                return Task.FromResult(new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded));
            }
        );

        Assert.False(called);
        Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, pausedResult.Outcome);
        Assert.Equal("Connector.ConnectionPaused", pausedResult.DiagnosticCode);
        Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, reauthResult.Outcome);
        Assert.Equal("Connector.ReauthRequired", reauthResult.DiagnosticCode);
    }

    [Fact]
    public void AddCoreApplicationResolvesAllConnectionLifecycleContractsWithValidation()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCoreApplication();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false }
        );
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        Assert.NotNull(sp.GetRequiredService<IOperationConnectionPinStore>());
        Assert.NotNull(sp.GetRequiredService<IConnectionQuarantineStore>());
        Assert.IsType<FailClosedConnectionBindingCatalog>(
            sp.GetRequiredService<IConnectionBindingCatalog>()
        );
        Assert.NotNull(sp.GetRequiredService<IDeterministicConnectionResolver>());
        Assert.NotNull(sp.GetRequiredService<IConnectionLifecycleCoordinator>());
        Assert.NotNull(sp.GetRequiredService<IConnectorEgressPolicy>());
        Assert.NotNull(sp.GetRequiredService<IConnectorOperationJournal>());
        Assert.NotNull(sp.GetRequiredService<IConnectorCircuitBreakerRegistry>());
        Assert.NotNull(sp.GetRequiredService<IConnectorDelayProvider>());
        Assert.NotNull(sp.GetRequiredService<IConnectorResilientExecutor>());
    }

    [Fact]
    public async Task ConcurrentExecutorsDispatchOnceAndReleaseTheOperationAfterCompletion()
    {
        var clock = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(clock);
        var first = CreateExecutor(Conn1, TenantA, "acct_1", clock, journal);
        var second = CreateExecutor(Conn1, TenantA, "acct_1", clock, journal);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;

        Task<ConnectorResilientExecutionResult> Send(ConnectorResilientExecutor executor) =>
            executor.ExecuteAsync(
                new TestAdapter(),
                Context(TenantA, Conn1, "acct_1", "payments.charge"),
                Snapshot(TenantA, Conn1, "acct_1"),
                "same-operation",
                "same-key",
                ConnectorOperationSafety.IdempotentWrite,
                async (_, _, _) =>
                {
                    if (Interlocked.Increment(ref calls) == 1)
                    {
                        entered.TrySetResult();
                        await release.Task;
                    }

                    return new ConnectorRemoteCallResponse(ConnectorRemoteCallOutcomeKind.Succeeded);
                }
            );

        var pending = Send(first);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var duplicate = await Send(second);
            Assert.Equal("Connector.OperationInProgress", duplicate.DiagnosticCode);
            var reconciliation = await second.ReconcileAsync(
                new TestAdapter(),
                TenantA,
                ActorId,
                "same-operation",
                "1.0.0",
                "payments.reconcile",
                "payments.reconcile",
                "corr-in-flight",
                Snapshot(TenantA, Conn1, "acct_1"),
                (_, _, _) => throw new InvalidOperationException("Unexpected reconciliation")
            );
            Assert.Equal(ConnectorReconciliationStatus.StillUnknown, reconciliation.Status);
            Assert.Equal(0, duplicate.AttemptsUsed);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.True((await pending).IsSucceeded);
        Assert.True((await Send(second)).IsSucceeded);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task InvalidOperationSafetyCannotDispatchOrAcquireAnIntent()
    {
        var clock = new MutableTimeProvider(BaseNow);
        var journal = new InMemoryConnectorOperationJournal(clock);
        var executor = CreateExecutor(Conn1, TenantA, "acct_1", clock, journal);
        var result = await executor.ExecuteAsync(
            new TestAdapter(),
            Context(TenantA, Conn1, "acct_1", "payments.charge"),
            Snapshot(TenantA, Conn1, "acct_1"),
            "bad-safety",
            null,
            (ConnectorOperationSafety)999,
            (_, _, _) => throw new InvalidOperationException("Unexpected dispatch")
        );
        Assert.Equal("Connector.InvalidOperationSafety", result.DiagnosticCode);
        Assert.Null(await journal.GetAsync(TenantA, "bad-safety"));
    }

    [Theory]
    [InlineData("sc_stage_sample")]
    [InlineData("sc_dev_sample")]
    public async Task NonProductionKeysAreRedactedInDiagnosticsAndOutboundMetadata(string value)
    {
        var journal = new InMemoryConnectorOperationJournal();
        var intent = new ConnectorOperationRecord(
            TenantA,
            "stripe",
            Conn1,
            "acct_1",
            "diagnostics",
            null,
            ConnectorOperationSafety.SafeRead,
            ConnectorOperationExecutionStatus.PendingIntent,
            0,
            BaseNow,
            BaseNow,
            SanitizedDiagnosticCode: $"provider {value}"
        );
        var record = await journal.RecordIntentBeforeCallAsync(intent);
        Assert.Equal("Connector.RedactedDiagnosticCode", record.Value.SanitizedDiagnosticCode);

        var policy = new ConnectorEgressPolicy(NullLogger<ConnectorEgressPolicy>.Instance);
        var output = policy.MinimizeAndRedactOutboundMetadata(
            new Dictionary<string, string?> { ["notes"] = $"provider {value}" },
            new HashSet<string> { "notes" }
        );
        Assert.Equal("[REDACTED]", output["notes"]);
    }

    private static ConnectorResilientExecutor CreateExecutor(
        Guid connectionId,
        Guid tenantId,
        string externalAccountId,
        MutableTimeProvider timeProvider,
        IConnectorOperationJournal? journal = null,
        IConnectorCircuitBreakerRegistry? breaker = null,
        IConnectorDelayProvider? delayProvider = null,
        ILogger<ConnectorResilientExecutor>? logger = null
    ) =>
        CreateMultiConnectionExecutor(
            [Binding(connectionId, tenantId, externalAccountId)],
            timeProvider,
            journal,
            breaker,
            delayProvider,
            logger
        );

    private static ConnectorResilientExecutor CreateMultiConnectionExecutor(
        IReadOnlyList<ConnectionBindingDescriptor> bindings,
        MutableTimeProvider timeProvider,
        IConnectorOperationJournal? journal = null,
        IConnectorCircuitBreakerRegistry? breaker = null,
        IConnectorDelayProvider? delayProvider = null,
        ILogger<ConnectorResilientExecutor>? logger = null
    )
    {
        var resolver = new StubBindingResolver(bindings);
        var vault = new StubCredentialVault(bindings, timeProvider);
        var gate = new ConnectorPreCallGate(
            resolver,
            vault,
            new ConnectorRefreshCoordinator(),
            new StubDateTimeProvider(timeProvider),
            NullLogger<ConnectorPreCallGate>.Instance
        );

        return new ConnectorResilientExecutor(
            gate,
            new ConnectionLifecycleCoordinator(timeProvider),
            journal ?? new InMemoryConnectorOperationJournal(timeProvider),
            breaker ?? new InMemoryConnectorCircuitBreakerRegistry(),
            delayProvider ?? new RecordingDelayProvider(),
            logger ?? NullLogger<ConnectorResilientExecutor>.Instance,
            timeProvider,
            jitterSampler: () => 0.0
        );
    }

    private static ConnectionBindingDescriptor Binding(
        Guid connectionId,
        Guid tenantId,
        string externalAccountId
    ) =>
        new(
            connectionId,
            tenantId,
            "stripe",
            externalAccountId,
            "Tenant",
            IsActive: true,
            IsVerified: true,
            AllowsUse: true,
            AllowsAdministration: false,
            AllowedPurposes: new HashSet<string>(
                ["payments.charge", "payments.read", "payments.reconcile"],
                StringComparer.OrdinalIgnoreCase
            ),
            ObservedAtUtc: BaseNow
        );

    private static ConnectorOperationContext Context(
        Guid tenantId,
        Guid connectionId,
        string externalAccountId,
        string purpose
    ) =>
        new(
            tenantId,
            connectionId,
            "stripe",
            externalAccountId,
            "1.0.0",
            purpose,
            purpose,
            ActorId,
            "corr-1",
            externalAccountId
        );

    private static ConnectionStateSnapshot Snapshot(
        Guid tenantId,
        Guid connectionId,
        string externalAccountId,
        ConnectionLifecycleState lifecycle = ConnectionLifecycleState.Active,
        ConnectionAuthState auth = ConnectionAuthState.Authorized
    ) =>
        new(
            connectionId,
            tenantId,
            "stripe",
            externalAccountId,
            lifecycle,
            auth,
            new ConnectionHealthObservation(ConnectionHealthStatus.Healthy, BaseNow, TimeSpan.FromMinutes(5)),
            BaseNow
        );

    private sealed class TestAdapter : IConnectorAdapter
    {
        public string ProviderKey => "stripe";
        public string ContractVersion => "1.0.0";
        public IReadOnlySet<string> SupportedCapabilities { get; } =
            new HashSet<string>(
                ["payments.charge", "payments.read", "payments.reconcile"],
                StringComparer.OrdinalIgnoreCase
            );

        public bool Supports(string capability) => SupportedCapabilities.Contains(capability);
    }

    private sealed class StubBindingResolver(IReadOnlyList<ConnectionBindingDescriptor> bindings)
        : IConnectionBindingResolver
    {
        public Task<ConnectionBindingResolution> ResolveUseBindingAsync(
            Guid tenantId,
            string providerKey,
            Guid? explicitConnectionId,
            string externalAccountId,
            string purpose,
            Guid actorPrincipalId,
            CancellationToken ct = default
        )
        {
            var match = bindings.FirstOrDefault(b =>
                b.TenantId == tenantId
                && string.Equals(b.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
                && (explicitConnectionId is null || b.ConnectionId == explicitConnectionId.Value)
                && (
                    string.IsNullOrWhiteSpace(externalAccountId)
                    || string.Equals(
                        b.ExternalAccountId,
                        externalAccountId,
                        StringComparison.Ordinal
                    )
                )
            );
            return Task.FromResult(
                match is null
                    ? new ConnectionBindingResolution(ConnectionBindingResolutionStatus.NotFound)
                : !match.IsActive || !match.AllowsUse
                    ? new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Revoked)
                : !match.IsVerified
                    ? new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Unavailable)
                : new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Resolved, match)
            );
        }
    }

    private sealed class StubCredentialVault(
        IReadOnlyList<ConnectionBindingDescriptor> bindings,
        MutableTimeProvider timeProvider
    ) : IConnectorCredentialVault
    {
        public Task<ConnectorCredentialAcquireResult> AcquireUseOnlyHandleAsync(
            ConnectorOperationContext context,
            CancellationToken ct = default
        )
        {
            var binding = bindings.FirstOrDefault(b =>
                b.TenantId == context.TenantId && b.ConnectionId == context.ConnectionId
            );
            if (binding is null)
            {
                return Task.FromResult(
                    new ConnectorCredentialAcquireResult(ConnectorCredentialAcquireStatus.NotFound)
                );
            }

            return Task.FromResult(
                new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    new StubVaultHandle(
                        binding.ConnectionId,
                        binding.TenantId,
                        binding.ProviderKey,
                        context.ContractVersion,
                        binding.ExternalAccountId,
                        timeProvider.GetUtcNow().AddHours(1),
                        binding.AllowedPurposes
                    )
                )
            );
        }

        public Task<ConnectorCredentialAcquireResult> RefreshUseOnlyHandleAsync(
            ConnectorOperationContext context,
            IConnectorCredentialVaultHandle staleHandle,
            CancellationToken ct = default
        ) => AcquireUseOnlyHandleAsync(context, ct);
    }

    private sealed class StubVaultHandle(
        Guid connectionId,
        Guid tenantId,
        string providerKey,
        string contractVersion,
        string externalAccountId,
        DateTimeOffset expiresAtUtc,
        IReadOnlySet<string> allowedPurposes
    ) : IConnectorCredentialVaultHandle
    {
        public Guid ConnectionId => connectionId;
        public Guid TenantId => tenantId;
        public string ProviderKey => providerKey;
        public string ContractVersion => contractVersion;
        public string ExternalAccountId => externalAccountId;
        public DateTimeOffset? ExpiresAtUtc => expiresAtUtc;
        public bool IsUseOnly => true;
        public IReadOnlySet<string> AllowedCapabilities => allowedPurposes;
        public IReadOnlySet<string> AllowedPurposes => allowedPurposes;

        public bool IsExpiredAt(DateTimeOffset utcNow) => utcNow >= expiresAtUtc;
    }

    private sealed class RecordingDelayProvider : IConnectorDelayProvider
    {
        public List<TimeSpan> RecordedDelays { get; } = [];

        public Task DelayAsync(TimeSpan delay, CancellationToken ct = default)
        {
            RecordedDelays.Add(delay);
            return Task.CompletedTask;
        }
    }

    private sealed class AdvancingDelayProvider(
        MutableTimeProvider timeProvider,
        List<ConnectionBindingDescriptor> bindings,
        bool revokeDuringDelay = false
    ) : IConnectorDelayProvider
    {
        public Task DelayAsync(TimeSpan delay, CancellationToken ct = default)
        {
            timeProvider.Advance(delay);
            if (revokeDuringDelay && bindings.Count > 0)
            {
                bindings[0] = bindings[0] with { IsActive = false, AllowsUse = false };
            }

            return Task.CompletedTask;
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }

    private sealed class StubDateTimeProvider(MutableTimeProvider inner) : IDateTimeProvider
    {
        public DateTime UtcNow => inner.GetUtcNow().UtcDateTime;
        public DateTime Now => UtcNow;
    }
}
