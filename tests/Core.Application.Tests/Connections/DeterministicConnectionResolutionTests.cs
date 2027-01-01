using Core.Application.Abstractions.Connections;
using Core.Application.Services.Connections;
using Microsoft.Extensions.Logging.Abstractions;

namespace Core.Application.Tests.Connections;

public sealed class DeterministicConnectionResolutionTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ActorId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Theory]
    [InlineData("acct_a")]
    [InlineData(" acct_A ")]
    public async Task AccountSelection_PreservesOpaqueIdentity(string requested)
    {
        var id = Guid.NewGuid();
        var sut = CreateSut(
            new InMemoryTestCatalog(
                tenantBindings:
                [
                    Candidate(id, TenantA, "stripe", "acct_A", purposes: ["payments.charge"]),
                ]
            )
        );
        var request = new ConnectionResolutionRequest(
            TenantA,
            "stripe",
            "payments.charge",
            ActorId,
            ExplicitExternalAccountId: requested
        );

        var byAccount = await sut.ResolveAsync(request);
        var byId = await sut.ResolveAsync(request with { ExplicitConnectionId = id });

        Assert.Equal(ConnectionBindingResolutionStatus.NotFound, byAccount.Status);
        Assert.Equal(ConnectionBindingResolutionStatus.AccountMismatch, byId.Status);
    }

    [Fact]
    public async Task UnverifiedPaymentBinding_IsNotMaskedByVerifiedWebhookBinding()
    {
        var sut = CreateSut(
            new InMemoryTestCatalog(
                tenantBindings:
                [
                    Candidate(
                        Guid.NewGuid(),
                        TenantA,
                        "stripe",
                        "acct_A",
                        isVerified: false,
                        purposes: ["payments.charge"]
                    ),
                    Candidate(
                        Guid.NewGuid(),
                        TenantA,
                        "stripe",
                        "acct_B",
                        purposes: ["webhooks.deliver"]
                    ),
                ]
            )
        );

        var result = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId)
        );

        Assert.Equal(ConnectionBindingResolutionStatus.Unavailable, result.Status);
        Assert.Equal("Connector.TenantBindingUnverified", result.DiagnosticCode);
    }

    [Fact]
    public async Task ResolveAsyncExplicitSelectionTakesPrecedenceOverDefaultAndPlatformBindings()
    {
        var explicitConnId = Guid.NewGuid();
        var defaultConnId = Guid.NewGuid();
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(explicitConnId, TenantA, "stripe", "acct_explicit", isDefault: false, purposes: ["payments.charge"]),
                Candidate(defaultConnId, TenantA, "stripe", "acct_default", isDefault: true, purposes: ["payments.charge"]),
            ],
            platformBindings:
            [
                Candidate(Guid.NewGuid(), Guid.Empty, "stripe", "acct_platform", isDefault: true, isPlatformManaged: true, purposes: ["payments.charge"]),
            ]
        );
        var sut = CreateSut(catalog);

        var result = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.charge",
                ActorId,
                ExplicitConnectionId: explicitConnId,
                AllowTenantDefaultFallback: true,
                AllowPlatformManagedFallback: true
            )
        );

        Assert.True(result.IsResolved);
        Assert.Equal(ConnectionResolutionTier.ExplicitSelection, result.Tier);
        Assert.NotNull(result.Binding);
        Assert.Equal(explicitConnId, result.Binding.ConnectionId);
        Assert.Equal("acct_explicit", result.Binding.ExternalAccountId);
    }

    [Fact]
    public async Task ResolveAsyncInvalidOrUnauthorizedExplicitSelectionNeverFallsThroughToDefault()
    {
        var revokedExplicitId = Guid.NewGuid();
        var unverifiedExplicitId = Guid.NewGuid();
        var wrongPurposeExplicitId = Guid.NewGuid();
        var activeDefaultId = Guid.NewGuid();

        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(revokedExplicitId, TenantA, "stripe", "acct_revoked", isActive: false, allowsUse: false, purposes: ["payments.charge"]),
                Candidate(unverifiedExplicitId, TenantA, "stripe", "acct_unverified", isVerified: false, purposes: ["payments.charge"]),
                Candidate(wrongPurposeExplicitId, TenantA, "stripe", "acct_webhooks", purposes: ["webhooks.deliver"]),
                Candidate(activeDefaultId, TenantA, "stripe", "acct_default", isDefault: true, purposes: ["payments.charge"]),
            ]
        );
        var sut = CreateSut(catalog);

        var missing = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: Guid.NewGuid())
        );
        var revoked = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: revokedExplicitId)
        );
        var unverified = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: unverifiedExplicitId)
        );
        var wrongPurpose = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: wrongPurposeExplicitId)
        );
        var wrongAccount = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.charge",
                ActorId,
                ExplicitConnectionId: activeDefaultId,
                ExplicitExternalAccountId: "acct_other"
            )
        );

        Assert.Equal(ConnectionBindingResolutionStatus.NotFound, missing.Status);
        Assert.False(missing.IsResolved);

        Assert.Equal(ConnectionBindingResolutionStatus.Revoked, revoked.Status);
        Assert.False(revoked.IsResolved);

        Assert.Equal(ConnectionBindingResolutionStatus.Unavailable, unverified.Status);
        Assert.False(unverified.IsResolved);

        Assert.Equal(ConnectionBindingResolutionStatus.PurposeDenied, wrongPurpose.Status);
        Assert.False(wrongPurpose.IsResolved);

        Assert.Equal(ConnectionBindingResolutionStatus.AccountMismatch, wrongAccount.Status);
        Assert.False(wrongAccount.IsResolved);
        Assert.NotNull(wrongAccount.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.UnauthorizedFallbackAttempt, wrongAccount.QuarantineEntry.Reason);
    }

    [Fact]
    public async Task ResolveAsyncMultipleActiveAccountsWithoutDefaultQuarantinesAmbiguity()
    {
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(Guid.NewGuid(), TenantA, "stripe", "acct_1", isDefault: false, purposes: ["payments.charge"]),
                Candidate(Guid.NewGuid(), TenantA, "stripe", "acct_2", isDefault: false, purposes: ["payments.charge"]),
            ]
        );
        var quarantine = new InMemoryConnectionQuarantineStore();
        var sut = CreateSut(catalog, quarantineStore: quarantine);

        var result = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId)
        );

        Assert.False(result.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AmbiguousSelection, result.Status);
        Assert.NotNull(result.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.AmbiguousMultipleAccounts, result.QuarantineEntry.Reason);
        Assert.Single(await quarantine.GetByTenantAsync(TenantA));
    }

    [Fact]
    public async Task ResolveAsyncMultipleTenantDefaultsQuarantinesConflictInsteadOfPickingFirst()
    {
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(Guid.NewGuid(), TenantA, "stripe", "acct_d1", isDefault: true, purposes: ["payments.charge"]),
                Candidate(Guid.NewGuid(), TenantA, "stripe", "acct_d2", isDefault: true, purposes: ["payments.charge"]),
            ]
        );
        var quarantine = new InMemoryConnectionQuarantineStore();
        var sut = CreateSut(catalog, quarantineStore: quarantine);

        var result = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId)
        );

        Assert.False(result.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AmbiguousSelection, result.Status);
        Assert.NotNull(result.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.MultipleTenantDefaults, result.QuarantineEntry.Reason);
        Assert.Single(await quarantine.GetByTenantAsync(TenantA));
    }

    [Fact]
    public async Task ResolveAsyncUniquePurposeBindingResolvesWithoutNeedingDefault()
    {
        var chargeConnId = Guid.NewGuid();
        var webhookDefaultId = Guid.NewGuid();
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(chargeConnId, TenantA, "stripe", "acct_charge", isDefault: false, purposes: ["payments.charge"]),
                Candidate(webhookDefaultId, TenantA, "stripe", "acct_webhooks", isDefault: true, purposes: ["webhooks.deliver"]),
            ]
        );
        var sut = CreateSut(catalog);

        var result = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId)
        );

        Assert.True(result.IsResolved);
        Assert.Equal(ConnectionResolutionTier.PurposeBinding, result.Tier);
        Assert.NotNull(result.Binding);
        Assert.Equal(chargeConnId, result.Binding.ConnectionId);
    }

    [Fact]
    public async Task ResolveAsyncPermittedTenantDefaultResolvesOnlyWhenFallbackIsAllowed()
    {
        var defaultConnId = Guid.NewGuid();
        var secondaryConnId = Guid.NewGuid();
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(defaultConnId, TenantA, "stripe", "acct_default", isDefault: true, purposes: ["payments.charge"]),
                Candidate(secondaryConnId, TenantA, "stripe", "acct_secondary", isDefault: false, purposes: ["payments.charge"]),
            ]
        );
        var sut = CreateSut(catalog);

        var allowed = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, AllowTenantDefaultFallback: true)
        );
        var disallowed = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, AllowTenantDefaultFallback: false)
        );

        Assert.True(allowed.IsResolved);
        Assert.Equal(ConnectionResolutionTier.TenantDefault, allowed.Tier);
        Assert.NotNull(allowed.Binding);
        Assert.Equal(defaultConnId, allowed.Binding.ConnectionId);

        Assert.False(disallowed.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AmbiguousSelection, disallowed.Status);
        Assert.NotNull(disallowed.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.UnauthorizedFallbackAttempt, disallowed.QuarantineEntry.Reason);
    }

    [Fact]
    public async Task ResolveAsyncPlatformManagedFallbackAppliesOnlyWhenTenantHasZeroBindings()
    {
        var platformConnId = Guid.NewGuid();
        var catalogWithoutTenant = new InMemoryTestCatalog(
            tenantBindings: [],
            platformBindings:
            [
                Candidate(platformConnId, Guid.Empty, "stripe", "acct_platform", isDefault: false, isPlatformManaged: true, purposes: ["payments.charge"]),
            ]
        );
        var sutWithoutTenant = CreateSut(catalogWithoutTenant);

        var blockedByDefault = await sutWithoutTenant.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, AllowPlatformManagedFallback: false)
        );
        var permitted = await sutWithoutTenant.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, AllowPlatformManagedFallback: true)
        );

        Assert.False(blockedByDefault.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.NotFound, blockedByDefault.Status);

        Assert.True(permitted.IsResolved);
        Assert.Equal(ConnectionResolutionTier.PlatformManaged, permitted.Tier);
        Assert.NotNull(permitted.Binding);
        Assert.Equal(platformConnId, permitted.Binding.ConnectionId);

        // Tenant with a broken/revoked tenant binding MUST NOT fall back to platform-managed
        var catalogWithRevokedTenant = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(Guid.NewGuid(), TenantA, "stripe", "acct_tenant_revoked", isActive: false, allowsUse: false, purposes: ["payments.charge"]),
            ],
            platformBindings:
            [
                Candidate(platformConnId, Guid.Empty, "stripe", "acct_platform", isDefault: false, isPlatformManaged: true, purposes: ["payments.charge"]),
            ]
        );
        var sutWithRevoked = CreateSut(catalogWithRevokedTenant);

        var rejectedFallback = await sutWithRevoked.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, AllowPlatformManagedFallback: true)
        );

        Assert.False(rejectedFallback.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.Revoked, rejectedFallback.Status);
        Assert.NotNull(rejectedFallback.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.UnauthorizedFallbackAttempt, rejectedFallback.QuarantineEntry.Reason);
    }

    [Fact]
    public async Task ResolveAsyncHistoricalPinnedOperationKeepsOriginalAccountAfterTenantDefaultChanges()
    {
        var oldConnId = Guid.NewGuid();
        var newConnId = Guid.NewGuid();
        var mutableBindings = new List<ConnectionBindingCandidate>
        {
            Candidate(oldConnId, TenantA, "stripe", "acct_merchant_old", isDefault: true, purposes: ["payments.charge", "payments.refund"]),
            Candidate(newConnId, TenantA, "stripe", "acct_merchant_new", isDefault: false, purposes: ["payments.charge", "payments.refund"]),
        };
        var catalog = new InMemoryTestCatalog(tenantBindings: mutableBindings);
        var pinStore = new InMemoryOperationConnectionPinStore();
        var sut = CreateSut(catalog, pinStore);

        var initialCharge = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.charge",
                ActorId,
                Mode: ConnectionResolutionMode.NewOperation,
                OperationPinKey: "charge-order-1001"
            )
        );
        Assert.True(initialCharge.IsResolved);
        Assert.NotNull(initialCharge.Binding);
        Assert.Equal(oldConnId, initialCharge.Binding.ConnectionId);
        Assert.Equal("acct_merchant_old", initialCharge.Binding.ExternalAccountId);

        // Prospectively change tenant default to new merchant account
        mutableBindings[0] = mutableBindings[0] with { IsDefault = false };
        mutableBindings[1] = mutableBindings[1] with { IsDefault = true };

        var prospectiveCharge = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.charge",
                ActorId,
                Mode: ConnectionResolutionMode.NewOperation,
                OperationPinKey: "charge-order-1002"
            )
        );
        Assert.True(prospectiveCharge.IsResolved);
        Assert.NotNull(prospectiveCharge.Binding);
        Assert.Equal(newConnId, prospectiveCharge.Binding.ConnectionId);
        Assert.Equal("acct_merchant_new", prospectiveCharge.Binding.ExternalAccountId);

        // Historical refund for order-1001 MUST stay pinned to oldConnId / acct_merchant_old
        var historicalRefund = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.refund",
                ActorId,
                Mode: ConnectionResolutionMode.HistoricalPinnedOperation,
                OperationPinKey: "charge-order-1001"
            )
        );

        Assert.True(historicalRefund.IsResolved);
        Assert.Equal(ConnectionResolutionTier.PinnedOperation, historicalRefund.Tier);
        Assert.NotNull(historicalRefund.Binding);
        Assert.Equal(oldConnId, historicalRefund.Binding.ConnectionId);
        Assert.Equal("acct_merchant_old", historicalRefund.Binding.ExternalAccountId);
    }

    [Fact]
    public async Task ResolveAsyncHistoricalPinnedOperationFailsClosedAndQuarantinesWhenDriftedOrUnavailable()
    {
        var oldConnId = Guid.NewGuid();
        var currentDefaultId = Guid.NewGuid();
        var mutableBindings = new List<ConnectionBindingCandidate>
        {
            Candidate(oldConnId, TenantA, "stripe", "acct_old", isDefault: true, purposes: ["payments.charge", "payments.refund"]),
            Candidate(currentDefaultId, TenantA, "stripe", "acct_current", isDefault: false, purposes: ["payments.charge", "payments.refund"]),
        };
        var catalog = new InMemoryTestCatalog(tenantBindings: mutableBindings);
        var pinStore = new InMemoryOperationConnectionPinStore();
        var quarantine = new InMemoryConnectionQuarantineStore();
        var sut = CreateSut(catalog, pinStore, quarantine);

        var initial = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, OperationPinKey: "op-drift")
        );
        Assert.True(initial.IsResolved);

        // 1. Account ID drifted on pinned connection + default moved -> must quarantine, never reroute
        mutableBindings[0] = mutableBindings[0] with
        {
            ExternalAccountId = "acct_relinked_other",
            IsDefault = false,
        };
        mutableBindings[1] = mutableBindings[1] with { IsDefault = true };

        var drifted = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.refund",
                ActorId,
                Mode: ConnectionResolutionMode.HistoricalPinnedOperation,
                OperationPinKey: "op-drift"
            )
        );
        Assert.False(drifted.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AccountMismatch, drifted.Status);
        Assert.NotNull(drifted.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.HistoricalAccountMismatch, drifted.QuarantineEntry.Reason);

        // 2. Pinned connection becomes disabled/revoked -> must fail closed and quarantine
        mutableBindings[0] = mutableBindings[0] with
        {
            ExternalAccountId = "acct_old",
            IsActive = false,
            AllowsUse = false,
        };
        var disabled = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.refund",
                ActorId,
                Mode: ConnectionResolutionMode.HistoricalPinnedOperation,
                OperationPinKey: "op-drift"
            )
        );
        Assert.False(disabled.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.Revoked, disabled.Status);
        Assert.NotNull(disabled.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.HistoricalBindingUnavailable, disabled.QuarantineEntry.Reason);

        // 3. Explicit caller attempt to override historical connection -> rejected & quarantined
        var overridden = await sut.ResolveAsync(
            new ConnectionResolutionRequest(
                TenantA,
                "stripe",
                "payments.refund",
                ActorId,
                Mode: ConnectionResolutionMode.HistoricalPinnedOperation,
                ExplicitConnectionId: currentDefaultId,
                OperationPinKey: "op-drift"
            )
        );
        Assert.False(overridden.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AccountMismatch, overridden.Status);
        Assert.NotNull(overridden.QuarantineEntry);
        Assert.Equal(ConnectionQuarantineReason.UnauthorizedFallbackAttempt, overridden.QuarantineEntry.Reason);

        Assert.Equal(3, (await quarantine.GetByTenantAsync(TenantA)).Count);
    }

    [Fact]
    public async Task ResolveAsyncReusedOperationPinKeyCannotBindToDifferentConnection()
    {
        var conn1 = Guid.NewGuid();
        var conn2 = Guid.NewGuid();
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(conn1, TenantA, "stripe", "acct_1", purposes: ["payments.charge"]),
                Candidate(conn2, TenantA, "stripe", "acct_2", purposes: ["payments.charge"]),
            ]
        );
        var pinStore = new InMemoryOperationConnectionPinStore();
        var sut = CreateSut(catalog, pinStore);

        var first = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: conn1, OperationPinKey: "idemp-1")
        );
        Assert.True(first.IsResolved);

        var secondDifferent = await sut.ResolveAsync(
            new ConnectionResolutionRequest(TenantA, "stripe", "payments.charge", ActorId, ExplicitConnectionId: conn2, OperationPinKey: "idemp-1")
        );
        Assert.False(secondDifferent.IsResolved);
        Assert.Equal(ConnectionBindingResolutionStatus.AccountMismatch, secondDifferent.Status);

        var storedPin = await pinStore.GetAsync(TenantA, "idemp-1");
        Assert.NotNull(storedPin);
        Assert.Equal(conn1, storedPin.ConnectionId);
        Assert.Equal("acct_1", storedPin.ExternalAccountId);
    }

    [Fact]
    public async Task ResolveUseBindingAsyncBridgesW1ContractSafelyAcrossTenants()
    {
        var tenantAConn = Guid.NewGuid();
        var catalog = new InMemoryTestCatalog(
            tenantBindings:
            [
                Candidate(tenantAConn, TenantA, "stripe", "acct_a", isDefault: true, purposes: ["payments.charge"]),
            ],
            platformBindings:
            [
                Candidate(Guid.NewGuid(), Guid.Empty, "stripe", "acct_platform", isPlatformManaged: true, purposes: ["payments.charge"]),
            ]
        );
        var sut = CreateSut(catalog);

        var resolvedA = await sut.ResolveUseBindingAsync(TenantA, "stripe", null, string.Empty, "payments.charge", ActorId);
        var isolatedB = await sut.ResolveUseBindingAsync(TenantB, "stripe", null, string.Empty, "payments.charge", ActorId);

        Assert.Equal(ConnectionBindingResolutionStatus.Resolved, resolvedA.Status);
        Assert.NotNull(resolvedA.Binding);
        Assert.Equal(tenantAConn, resolvedA.Binding.ConnectionId);

        Assert.Equal(ConnectionBindingResolutionStatus.NotFound, isolatedB.Status);
        Assert.Null(isolatedB.Binding);
    }

    private static DeterministicConnectionResolver CreateSut(
        IConnectionBindingCatalog catalog,
        IOperationConnectionPinStore? pinStore = null,
        IConnectionQuarantineStore? quarantineStore = null
    ) =>
        new(
            catalog,
            pinStore ?? new InMemoryOperationConnectionPinStore(),
            quarantineStore ?? new InMemoryConnectionQuarantineStore(),
            NullLogger<DeterministicConnectionResolver>.Instance
        );

    private static ConnectionBindingCandidate Candidate(
        Guid connectionId,
        Guid tenantId,
        string providerKey,
        string externalAccountId,
        bool isDefault = false,
        bool isPlatformManaged = false,
        bool isActive = true,
        bool isVerified = true,
        bool allowsUse = true,
        bool allowsAdministration = false,
        IEnumerable<string>? purposes = null
    ) =>
        new(
            ConnectionId: connectionId,
            TenantId: tenantId,
            ProviderKey: providerKey,
            ExternalAccountId: externalAccountId,
            OwnerPrincipalType: isPlatformManaged ? "Platform" : "Tenant",
            IsDefault: isDefault,
            IsPlatformManaged: isPlatformManaged,
            IsActive: isActive,
            IsVerified: isVerified,
            AllowsUse: allowsUse,
            AllowsAdministration: allowsAdministration,
            AllowedPurposes: new HashSet<string>(purposes ?? ["payments.charge"], StringComparer.OrdinalIgnoreCase),
            ObservedAtUtc: DateTimeOffset.UtcNow
        );

    private sealed class InMemoryTestCatalog(
        IReadOnlyList<ConnectionBindingCandidate>? tenantBindings = null,
        IReadOnlyList<ConnectionBindingCandidate>? platformBindings = null
    ) : IConnectionBindingCatalog
    {
        private readonly IReadOnlyList<ConnectionBindingCandidate> _tenantBindings = tenantBindings ?? [];
        private readonly IReadOnlyList<ConnectionBindingCandidate> _platformBindings = platformBindings ?? [];

        public Task<IReadOnlyList<ConnectionBindingCandidate>> GetTenantBindingsAsync(
            Guid tenantId,
            string providerKey,
            CancellationToken ct = default
        )
        {
            var result = _tenantBindings
                .Where(b =>
                    b.TenantId == tenantId
                    && string.Equals(b.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();
            return Task.FromResult<IReadOnlyList<ConnectionBindingCandidate>>(result);
        }

        public Task<IReadOnlyList<ConnectionBindingCandidate>> GetPlatformManagedBindingsAsync(
            string providerKey,
            CancellationToken ct = default
        )
        {
            var result = _platformBindings
                .Where(b => string.Equals(b.ProviderKey, providerKey, StringComparison.OrdinalIgnoreCase))
                .ToList();
            return Task.FromResult<IReadOnlyList<ConnectionBindingCandidate>>(result);
        }
    }
}
