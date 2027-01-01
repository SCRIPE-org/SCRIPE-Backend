using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Connections;
using Core.Application.Services.Connections;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Core.Application.Tests.Connections;

public sealed class ConnectorAdapterPreCallGateTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ConnectionId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ActorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTime FixedUtcNow = new(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Gate1UnsupportedCapabilityOrVersionStopsBeforeBindingOrVaultRetrieval()
    {
        var adapter = new StubAdapter(
            "stripe",
            "1.2.0",
            new HashSet<string>(StringComparer.Ordinal) { "payments.capture" }
        );
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        var vault = Substitute.For<IConnectorCredentialVault>();
        var gate = CreateGate(bindingResolver, vault);

        var unsupported = await gate.AuthorizeAsync(
            adapter,
            CreateContext(capability: "payments.refund")
        );
        var incompatibleMajor = await gate.AuthorizeAsync(
            adapter,
            CreateContext(contractVersion: "2.0.0")
        );

        unsupported.IsSuccess.Should().BeFalse();
        unsupported.Outcome.Should().Be(ConnectorOperationOutcome.UnsupportedCapability);
        unsupported.ToResult().IsFailure.Should().BeTrue();

        incompatibleMajor.IsSuccess.Should().BeFalse();
        incompatibleMajor.Outcome.Should().Be(ConnectorOperationOutcome.UnsupportedCapability);

        await bindingResolver
            .DidNotReceiveWithAnyArgs()
            .ResolveUseBindingAsync(default, default!, default, default!, default!, default, default);
        await vault.DidNotReceiveWithAnyArgs().AcquireUseOnlyHandleAsync(default!, default);
    }

    [Fact]
    public async Task Gate2AmbiguousMultiAccountBindingFailsClosedWithoutFallback()
    {
        var adapter = CreateDefaultAdapter();
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        bindingResolver
            .ResolveUseBindingAsync(
                TenantA,
                "stripe",
                ConnectionId,
                "acct_123",
                "payments.charge",
                ActorId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ConnectionBindingResolution(
                    ConnectionBindingResolutionStatus.AmbiguousSelection,
                    DiagnosticCode: "MultipleAccounts"
                )
            );
        var vault = Substitute.For<IConnectorCredentialVault>();
        var gate = CreateGate(bindingResolver, vault);

        var result = await gate.AuthorizeAsync(adapter, CreateContext());

        result.IsSuccess.Should().BeFalse();
        result.Outcome.Should().Be(ConnectorOperationOutcome.UnauthorizedBinding);
        result.Error.Code.Should().Be("Connector.AmbiguousBinding");
        await vault.DidNotReceiveWithAnyArgs().AcquireUseOnlyHandleAsync(default!, default);
    }

    [Theory]
    [InlineData(ConnectionBindingResolutionStatus.Revoked)]
    [InlineData(ConnectionBindingResolutionStatus.PurposeDenied)]
    [InlineData(ConnectionBindingResolutionStatus.NotFound)]
    public async Task Gate2TenantSwapRevokedOrUnauthorizedPurposeDeniedBeforeVaultRead(
        ConnectionBindingResolutionStatus status
    )
    {
        var adapter = CreateDefaultAdapter();
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new ConnectionBindingResolution(status));
        var vault = Substitute.For<IConnectorCredentialVault>();
        var gate = CreateGate(bindingResolver, vault);

        var statusResult = await gate.AuthorizeAsync(adapter, CreateContext());
        statusResult.Outcome.Should().Be(ConnectorOperationOutcome.UnauthorizedBinding);

        // Also reject mismatched tenant returned inside a binding descriptor.
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ConnectionBindingResolution(
                    ConnectionBindingResolutionStatus.Resolved,
                    CreateBinding(tenantId: TenantB)
                )
            );

        var tenantSwapResult = await gate.AuthorizeAsync(adapter, CreateContext());
        tenantSwapResult.Outcome.Should().Be(ConnectorOperationOutcome.UnauthorizedBinding);
        await vault.DidNotReceiveWithAnyArgs().AcquireUseOnlyHandleAsync(default!, default);
    }

    [Fact]
    public async Task Gate5HistoricalAccountChangeOnSameConnectionReturnsAccountMismatchBeforeVault()
    {
        var adapter = CreateDefaultAdapter();
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ConnectionBindingResolution(
                    ConnectionBindingResolutionStatus.Resolved,
                    CreateBinding(externalAccountId: "acct_new_merchant")
                )
            );
        var vault = Substitute.For<IConnectorCredentialVault>();
        var gate = CreateGate(bindingResolver, vault);

        var context = CreateContext(
            externalAccountId: "acct_new_merchant",
            expectedPriorExternalAccountId: "acct_original_merchant"
        );
        var result = await gate.AuthorizeAsync(adapter, context);

        result.IsSuccess.Should().BeFalse();
        result.Outcome.Should().Be(ConnectorOperationOutcome.AccountMismatch);
        result.Error.Code.Should().Be("Connector.HistoricalAccountMismatch");
        await vault.DidNotReceiveWithAnyArgs().AcquireUseOnlyHandleAsync(default!, default);
    }

    [Fact]
    public async Task Gate4ConcurrentExpiredHandleRefreshRunsSingleRefreshAndHonorsPostRefreshRevocation()
    {
        var adapter = CreateDefaultAdapter();
        var activeBinding = true;
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromResult(
                    activeBinding
                        ? new ConnectionBindingResolution(
                            ConnectionBindingResolutionStatus.Resolved,
                            CreateBinding()
                        )
                        : new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Revoked)
                )
            );

        var refreshCount = 0;
        var currentHandle = CreateHandle(expiresAtUtc: FixedUtcNow.AddMinutes(-5));
        var vault = Substitute.For<IConnectorCredentialVault>();
        vault
            .AcquireUseOnlyHandleAsync(Arg.Any<ConnectorOperationContext>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(
                    new ConnectorCredentialAcquireResult(
                        ConnectorCredentialAcquireStatus.Acquired,
                        currentHandle
                    )
                )
            );
        vault
            .RefreshUseOnlyHandleAsync(
                Arg.Any<ConnectorOperationContext>(),
                Arg.Any<IConnectorCredentialVaultHandle>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                Interlocked.Increment(ref refreshCount);
                await Task.Delay(30);
                currentHandle = CreateHandle(expiresAtUtc: FixedUtcNow.AddHours(1));
                return new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    currentHandle
                );
            });

        var gate = CreateGate(bindingResolver, vault);
        var context = CreateContext();

        var concurrentResults = await Task.WhenAll(
            gate.AuthorizeAsync(adapter, context),
            gate.AuthorizeAsync(adapter, context),
            gate.AuthorizeAsync(adapter, context)
        );

        refreshCount.Should().Be(1);
        concurrentResults.Should().AllSatisfy(r => r.IsSuccess.Should().BeTrue());

        // Now simulate a refresh where the grant is revoked mid-flight before completion.
        refreshCount = 0;
        currentHandle = CreateHandle(expiresAtUtc: FixedUtcNow.AddMinutes(-1));
        vault
            .RefreshUseOnlyHandleAsync(
                Arg.Any<ConnectorOperationContext>(),
                Arg.Any<IConnectorCredentialVaultHandle>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                Interlocked.Increment(ref refreshCount);
                activeBinding = false;
                await Task.Yield();
                currentHandle = CreateHandle(expiresAtUtc: FixedUtcNow.AddHours(1));
                return new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    currentHandle
                );
            });

        // Binding is still active on pre-check; flip activeBinding true only for the initial call,
        // then revoke during RefreshUseOnlyHandleAsync.
        var calls = 0;
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                calls++;
                return Task.FromResult(
                    calls == 1
                        ? new ConnectionBindingResolution(
                            ConnectionBindingResolutionStatus.Resolved,
                            CreateBinding()
                        )
                        : new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Revoked)
                );
            });

        var revokedMidRefresh = await gate.AuthorizeAsync(adapter, context);
        revokedMidRefresh.IsSuccess.Should().BeFalse();
        revokedMidRefresh.Outcome.Should().Be(ConnectorOperationOutcome.UnauthorizedBinding);
    }

    [Fact]
    public async Task LogsAndToStringNeverLeakCredentialMaterial()
    {
        const string sensitiveSecret = "sk_secret_do_not_log_987654321";
        var logger = new RecordingLogger<ConnectorPreCallGate>();
        var adapter = CreateDefaultAdapter();
        var bindingResolver = Substitute.For<IConnectionBindingResolver>();
        bindingResolver
            .ResolveUseBindingAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new ConnectionBindingResolution(ConnectionBindingResolutionStatus.Revoked));
        var vault = Substitute.For<IConnectorCredentialVault>();
        var gate = CreateGate(bindingResolver, vault, logger);

        var context = CreateContext();
        var handle = new StubHandle(
            ConnectionId,
            TenantA,
            "stripe",
            "1.0.0",
            "acct_123",
            FixedUtcNow.AddHours(1),
            IsUseOnly: true,
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge" },
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge" },
            sensitiveSecret
        );
        var acquireResult = new ConnectorCredentialAcquireResult(
            ConnectorCredentialAcquireStatus.Acquired,
            handle
        );

        await gate.AuthorizeAsync(adapter, context);

        handle.ToString().Should().NotContain(sensitiveSecret);
        acquireResult.ToString().Should().NotContain(sensitiveSecret);
        context.ToString().Should().NotContain(sensitiveSecret);
        logger.Entries.Should().NotBeEmpty();
        logger.Entries.Should().AllSatisfy(entry => entry.Should().NotContain(sensitiveSecret));
    }

    [Fact]
    public async Task FailClosedDefaultsReturnUnavailableWithoutFallback()
    {
        var adapter = CreateDefaultAdapter();
        var context = CreateContext();
        var defaultGate = new ConnectorPreCallGate(
            new FailClosedConnectionBindingResolver(),
            new FailClosedConnectorCredentialVault(),
            new ConnectorRefreshCoordinator(),
            Substitute.For<IDateTimeProvider>(),
            Substitute.For<ILogger<ConnectorPreCallGate>>()
        );

        var unavailableResult = await defaultGate.AuthorizeAsync(adapter, context);
        unavailableResult.IsSuccess.Should().BeFalse();
        unavailableResult.Outcome.Should().Be(ConnectorOperationOutcome.UnknownOutcome);
        unavailableResult.Error.Code.Should().Be("Connector.BindingUnavailable");

        var vaultUnavailable = await new FailClosedConnectorCredentialVault().AcquireUseOnlyHandleAsync(
            context
        );
        vaultUnavailable.Status.Should().Be(ConnectorCredentialAcquireStatus.Unavailable);
    }

    private static ConnectorPreCallGate CreateGate(
        IConnectionBindingResolver bindingResolver,
        IConnectorCredentialVault vault,
        ILogger<ConnectorPreCallGate>? logger = null
    )
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(FixedUtcNow);
        return new ConnectorPreCallGate(
            bindingResolver,
            vault,
            new ConnectorRefreshCoordinator(),
            clock,
            logger ?? Substitute.For<ILogger<ConnectorPreCallGate>>()
        );
    }

    private static StubAdapter CreateDefaultAdapter() =>
        new(
            "stripe",
            "1.2.0",
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge", "payments.capture" }
        );

    private static ConnectorOperationContext CreateContext(
        string capability = "payments.charge",
        string contractVersion = "1.0.0",
        string externalAccountId = "acct_123",
        string? expectedPriorExternalAccountId = null
    ) =>
        new(
            TenantA,
            ConnectionId,
            "stripe",
            externalAccountId,
            contractVersion,
            capability,
            "payments.charge",
            ActorId,
            "corr-967-01",
            expectedPriorExternalAccountId
        );

    private static ConnectionBindingDescriptor CreateBinding(
        Guid? tenantId = null,
        string externalAccountId = "acct_123"
    ) =>
        new(
            ConnectionId,
            tenantId ?? TenantA,
            "stripe",
            externalAccountId,
            "tenant_workload",
            IsActive: true,
            IsVerified: true,
            AllowsUse: true,
            AllowsAdministration: false,
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge" },
            FixedUtcNow
        );

    private static StubHandle CreateHandle(DateTimeOffset? expiresAtUtc) =>
        new(
            ConnectionId,
            TenantA,
            "stripe",
            "1.0.0",
            "acct_123",
            expiresAtUtc,
            IsUseOnly: true,
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge" },
            new HashSet<string>(StringComparer.Ordinal) { "payments.charge" },
            "ephemeral-raw-secret-never-exposed"
        );

    private sealed record StubAdapter(
        string ProviderKey,
        string ContractVersion,
        IReadOnlySet<string> SupportedCapabilities
    ) : IConnectorAdapter
    {
        public bool Supports(string capability) => SupportedCapabilities.Contains(capability);
    }

    private sealed record StubHandle(
        Guid ConnectionId,
        Guid TenantId,
        string ProviderKey,
        string ContractVersion,
        string ExternalAccountId,
        DateTimeOffset? ExpiresAtUtc,
        bool IsUseOnly,
        IReadOnlySet<string> AllowedCapabilities,
        IReadOnlySet<string> AllowedPurposes,
        string InternalSecret
    ) : IConnectorCredentialVaultHandle
    {
        public bool IsExpiredAt(DateTimeOffset utcNow) =>
            ExpiresAtUtc.HasValue && ExpiresAtUtc.Value <= utcNow;

        public override string ToString() =>
            $"StubHandle(ConnectionId={ConnectionId}, Provider={ProviderKey}, IsUseOnly={IsUseOnly})";
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add(formatter(state, exception));
    }
}
