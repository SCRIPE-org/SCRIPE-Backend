using System.Net;
using Core.Application.Abstractions.Connections;
using Core.Application.Common;
using Core.Application.Services.Connections;
using Microsoft.Extensions.Logging.Abstractions;

namespace Core.Application.Tests.Connections;

public sealed class ConnectionLifecycleAndEgressPolicyTests
{
    private static readonly Guid ConnectionId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EvaluateOperationReadinessPausedBlocksNewOutboundButPermitsInFlightReconciliation()
    {
        var sut = CreateLifecycleSut();
        var paused = Snapshot(
            lifecycle: ConnectionLifecycleState.Paused,
            auth: ConnectionAuthState.Authorized,
            health: ConnectionHealthStatus.Healthy
        );

        var newOutbound = sut.EvaluateOperationReadiness(
            paused,
            ConnectionOperationKind.NewOutboundAction,
            BaseNow
        );
        var reconcile = sut.EvaluateOperationReadiness(
            paused,
            ConnectionOperationKind.InFlightReconciliation,
            BaseNow
        );
        var readMeta = sut.EvaluateOperationReadiness(
            paused,
            ConnectionOperationKind.ReadMetadata,
            BaseNow
        );

        Assert.False(newOutbound.IsAllowed);
        Assert.Equal("Connector.ConnectionPaused", newOutbound.DiagnosticCode);

        Assert.True(reconcile.IsAllowed);
        Assert.Equal("Connector.AllowedPausedInFlightReconciliation", reconcile.DiagnosticCode);

        Assert.True(readMeta.IsAllowed);
    }

    [Theory]
    [InlineData(ConnectionLifecycleState.Paused, ConnectionAuthState.Authorized, ConnectionOperationKind.NewOutboundAction, "Connector.ConnectionPaused")]
    [InlineData(ConnectionLifecycleState.Suspended, ConnectionAuthState.Authorized, ConnectionOperationKind.InFlightReconciliation, "Connector.ConnectionSuspended")]
    [InlineData(ConnectionLifecycleState.Retired, ConnectionAuthState.Authorized, ConnectionOperationKind.ReadMetadata, "Connector.ConnectionRetired")]
    [InlineData(ConnectionLifecycleState.Active, ConnectionAuthState.ReauthRequired, ConnectionOperationKind.NewOutboundAction, "Connector.ReauthRequired")]
    [InlineData(ConnectionLifecycleState.Active, ConnectionAuthState.ReauthRequired, ConnectionOperationKind.InFlightReconciliation, "Connector.ReauthRequired")]
    [InlineData(ConnectionLifecycleState.Active, ConnectionAuthState.Revoked, ConnectionOperationKind.ReadMetadata, "Connector.AuthRevoked")]
    [InlineData(ConnectionLifecycleState.Active, ConnectionAuthState.Pending, ConnectionOperationKind.NewOutboundAction, "Connector.AuthPending")]
    public void EvaluateOperationReadinessHealthyTelemetryNeverOverridesLifecycleOrAuthAuthority(
        ConnectionLifecycleState lifecycle,
        ConnectionAuthState auth,
        ConnectionOperationKind operation,
        string expectedCode
    )
    {
        var sut = CreateLifecycleSut();
        var snapshot = Snapshot(
            lifecycle: lifecycle,
            auth: auth,
            health: ConnectionHealthStatus.Healthy
        );

        var decision = sut.EvaluateOperationReadiness(snapshot, operation, BaseNow);

        Assert.False(decision.IsAllowed);
        Assert.Equal(expectedCode, decision.DiagnosticCode);
        Assert.Equal(ConnectionHealthStatus.Healthy, decision.EffectiveHealthStatus);
        Assert.False(decision.IsHealthStale);
    }

    [Fact]
    public void EvaluateOperationReadinessStaleHealthReportsUnknownNeverHealthy()
    {
        var sut = CreateLifecycleSut();
        var expiredHealth = Snapshot(
            lifecycle: ConnectionLifecycleState.Active,
            auth: ConnectionAuthState.Authorized,
            health: ConnectionHealthStatus.Healthy,
            observedAtUtc: BaseNow.AddMinutes(-10),
            freshnessTtl: TimeSpan.FromMinutes(5)
        );
        var boundaryExpired = Snapshot(
            lifecycle: ConnectionLifecycleState.Active,
            auth: ConnectionAuthState.Authorized,
            health: ConnectionHealthStatus.Healthy,
            observedAtUtc: BaseNow.AddMinutes(-5),
            freshnessTtl: TimeSpan.FromMinutes(5)
        );

        var expiredDecision = sut.EvaluateOperationReadiness(
            expiredHealth,
            ConnectionOperationKind.NewOutboundAction,
            BaseNow
        );
        var boundaryDecision = sut.EvaluateOperationReadiness(
            boundaryExpired,
            ConnectionOperationKind.NewOutboundAction,
            BaseNow
        );

        Assert.True(expiredDecision.IsAllowed);
        Assert.True(expiredDecision.IsHealthStale);
        Assert.Equal(ConnectionHealthStatus.Unknown, expiredDecision.EffectiveHealthStatus);

        Assert.True(boundaryDecision.IsHealthStale);
        Assert.Equal(ConnectionHealthStatus.Unknown, boundaryDecision.EffectiveHealthStatus);
    }

    [Fact]
    public void EvaluateOperationReadinessActiveAuthorizedDegradedRemainsOperational()
    {
        var sut = CreateLifecycleSut();
        var degraded = Snapshot(
            lifecycle: ConnectionLifecycleState.Active,
            auth: ConnectionAuthState.Authorized,
            health: ConnectionHealthStatus.Degraded,
            failureCategory: ConnectionHealthFailureCategory.RateLimited
        );

        var decision = sut.EvaluateOperationReadiness(
            degraded,
            ConnectionOperationKind.NewOutboundAction,
            BaseNow
        );

        Assert.True(decision.IsAllowed);
        Assert.False(decision.IsHealthStale);
        Assert.Equal(ConnectionHealthStatus.Degraded, decision.EffectiveHealthStatus);
        Assert.Equal("Connector.AllowedDegradedHealth", decision.DiagnosticCode);
    }

    [Fact]
    public void RecordHealthObservationNeverMutatesLifecycleOrAuthDimensions()
    {
        var sut = CreateLifecycleSut();
        var initial = Snapshot(
            lifecycle: ConnectionLifecycleState.Paused,
            auth: ConnectionAuthState.ReauthRequired,
            health: ConnectionHealthStatus.Unavailable
        );

        var updated = sut.RecordHealthObservation(
            initial,
            new ConnectionHealthObservation(
                ConnectionHealthStatus.Healthy,
                BaseNow,
                TimeSpan.FromMinutes(5),
                ConnectionHealthFailureCategory.None,
                "ProbeOk"
            )
        );

        Assert.Equal(ConnectionLifecycleState.Paused, updated.LifecycleState);
        Assert.Equal(ConnectionAuthState.ReauthRequired, updated.AuthState);
        Assert.Equal(ConnectionHealthStatus.Healthy, updated.Health.Status);
    }

    [Fact]
    public void TransitionLifecycleRetiredIsTerminalAndActiveRequiresAuthorizedGrant()
    {
        var sut = CreateLifecycleSut();
        var retired = Snapshot(lifecycle: ConnectionLifecycleState.Retired, auth: ConnectionAuthState.Authorized);
        var pending = Snapshot(lifecycle: ConnectionLifecycleState.Configured, auth: ConnectionAuthState.Pending);

        var reactivate = sut.TransitionLifecycle(retired, ConnectionLifecycleState.Active);
        var activatePending = sut.TransitionLifecycle(pending, ConnectionLifecycleState.Active);

        Assert.True(reactivate.IsFailure);
        Assert.Equal(ErrorType.Conflict, reactivate.Error.Type);
        Assert.Equal("Connector.RetiredStateIsTerminal", reactivate.Error.Code);

        Assert.True(activatePending.IsFailure);
        Assert.Equal(ErrorType.Conflict, activatePending.Error.Type);
        Assert.Equal("Connector.CannotActivateWithoutAuthorization", activatePending.Error.Code);
    }

    [Theory]
    [InlineData((ConnectionLifecycleState)99, ConnectionAuthState.Authorized)]
    [InlineData(ConnectionLifecycleState.Active, (ConnectionAuthState)99)]
    [InlineData((ConnectionLifecycleState)99, (ConnectionAuthState)99)]
    public void EvaluateOperationReadinessUnknownEnumStatesFailClosed(
        ConnectionLifecycleState unknownLifecycle,
        ConnectionAuthState unknownAuth
    )
    {
        var sut = CreateLifecycleSut();
        var snapshot = Snapshot(lifecycle: unknownLifecycle, auth: unknownAuth);

        var decision = sut.EvaluateOperationReadiness(
            snapshot,
            ConnectionOperationKind.NewOutboundAction,
            BaseNow
        );

        Assert.False(decision.IsAllowed);
        Assert.Equal("Connector.UnsupportedState", decision.DiagnosticCode);
    }

    [Fact]
    public void CompleteReauthorizationPreservesSameAccountBindingAndRejectsChangedAccount()
    {
        var sut = CreateLifecycleSut();
        var pausedNeedsReauth = Snapshot(
            lifecycle: ConnectionLifecycleState.Paused,
            auth: ConnectionAuthState.ReauthRequired,
            externalAccountId: "acct_merchant_1"
        );

        var sameAccount = sut.CompleteReauthorization(pausedNeedsReauth, "acct_merchant_1", BaseNow);
        var changedAccount = sut.CompleteReauthorization(pausedNeedsReauth, "acct_merchant_2", BaseNow);

        Assert.True(sameAccount.IsSuccess);
        Assert.Equal(ConnectionId, sameAccount.Value.ConnectionId);
        Assert.Equal("acct_merchant_1", sameAccount.Value.ExternalAccountId);
        Assert.Equal(ConnectionAuthState.Authorized, sameAccount.Value.AuthState);
        Assert.Equal(ConnectionLifecycleState.Paused, sameAccount.Value.LifecycleState);

        Assert.True(changedAccount.IsFailure);
        Assert.Equal(ErrorType.Conflict, changedAccount.Error.Type);
        Assert.Equal("Connector.GovernedRelinkRequired", changedAccount.Error.Code);
    }

    [Fact]
    public async Task ValidateEgressUrlAsyncEnforcesHttpsDnsSsrfAndIsolatedPrivateAllowlist()
    {
        var publicIp = IPAddress.Parse("93.184.216.34");
        var sut = new ConnectorEgressPolicy(
            NullLogger<ConnectorEgressPolicy>.Instance,
            (host, _) =>
                host.ToLowerInvariant() switch
                {
                    "api.provider.example" => Task.FromResult<IPAddress[]>([publicIp]),
                    "rebind.provider.example" => Task.FromResult<IPAddress[]>([publicIp, IPAddress.Parse("10.0.0.5")]),
                    "internal.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("10.20.30.40")]),
                    "evil-meta.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("169.254.169.254")]),
                    "evil-linklocal.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("fe80::1")]),
                    "evil-loopback.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("127.0.0.1")]),
                    "evil-nat64.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("64:ff9b::169.254.169.254")]),
                    "evil-alibaba.relay.corp" => Task.FromResult<IPAddress[]>([IPAddress.Parse("100.100.100.200")]),
                    _ => Task.FromResult<IPAddress[]>([]),
                }
        );

        var publicOk = await sut.ValidateEgressUrlAsync("https://api.provider.example/v1/webhooks?debug=1");
        var httpBlocked = await sut.ValidateEgressUrlAsync("http://api.provider.example/v1/webhooks");
        var userInfoBlocked = await sut.ValidateEgressUrlAsync("https://user:pass@api.provider.example/v1/webhooks");
        var dnsPrivateBlocked = await sut.ValidateEgressUrlAsync("https://rebind.provider.example/v1/webhooks");
        var unallowlistedPrivate = await sut.ValidateEgressUrlAsync("https://internal.relay.corp/v1/webhooks");

        var allowlistedOptions = new ConnectorEgressValidationOptions(
            AllowPrivateNetworkOverride: true,
            AllowedPrivateHosts: new HashSet<string>(
                [
                    "internal.relay.corp",
                    "evil-meta.relay.corp",
                    "evil-linklocal.relay.corp",
                    "evil-loopback.relay.corp",
                    "evil-nat64.relay.corp",
                    "evil-alibaba.relay.corp",
                    "metadata.goog",
                    "localhost",
                ],
                StringComparer.OrdinalIgnoreCase
            )
        );
        var allowlistedPrivateOk = await sut.ValidateEgressUrlAsync("https://internal.relay.corp/v1/webhooks", allowlistedOptions);
        var metadataNeverAllowed = await sut.ValidateEgressUrlAsync("https://evil-meta.relay.corp/latest/meta-data", allowlistedOptions);
        var metadataTrailingDotBlocked = await sut.ValidateEgressUrlAsync("https://metadata.goog./computeMetadata/v1", allowlistedOptions);
        var linkLocalNeverAllowed = await sut.ValidateEgressUrlAsync("https://evil-linklocal.relay.corp/v1", allowlistedOptions);
        var loopbackNeverAllowed = await sut.ValidateEgressUrlAsync("https://evil-loopback.relay.corp/v1", allowlistedOptions);
        var nat64NeverAllowed = await sut.ValidateEgressUrlAsync("https://evil-nat64.relay.corp/v1", allowlistedOptions);
        var alibabaNeverAllowed = await sut.ValidateEgressUrlAsync("https://evil-alibaba.relay.corp/v1", allowlistedOptions);
        var localhostTrailingDotBlocked = await sut.ValidateEgressUrlAsync("https://localhost./v1", allowlistedOptions);

        Assert.True(publicOk.IsAllowed);
        Assert.Equal("https://api.provider.example", publicOk.SafeHostDisplay);

        Assert.False(httpBlocked.IsAllowed);
        Assert.False(userInfoBlocked.IsAllowed);
        Assert.False(dnsPrivateBlocked.IsAllowed);
        Assert.Equal("Connector.EgressPrivateNetworkBlocked", dnsPrivateBlocked.RejectionCode);

        Assert.False(unallowlistedPrivate.IsAllowed);
        Assert.True(allowlistedPrivateOk.IsAllowed);

        Assert.False(metadataNeverAllowed.IsAllowed);
        Assert.Equal("Connector.EgressMetadataIpBlocked", metadataNeverAllowed.RejectionCode);
        Assert.False(metadataTrailingDotBlocked.IsAllowed);
        Assert.Equal("Connector.EgressMetadataBlocked", metadataTrailingDotBlocked.RejectionCode);
        Assert.False(linkLocalNeverAllowed.IsAllowed);
        Assert.Equal("Connector.EgressMetadataIpBlocked", linkLocalNeverAllowed.RejectionCode);
        Assert.False(loopbackNeverAllowed.IsAllowed);
        Assert.Equal("Connector.EgressMetadataIpBlocked", loopbackNeverAllowed.RejectionCode);
        Assert.False(nat64NeverAllowed.IsAllowed);
        Assert.Equal("Connector.EgressMetadataIpBlocked", nat64NeverAllowed.RejectionCode);
        Assert.False(alibabaNeverAllowed.IsAllowed);
        Assert.Equal("Connector.EgressMetadataIpBlocked", alibabaNeverAllowed.RejectionCode);
        Assert.False(localhostTrailingDotBlocked.IsAllowed);
        Assert.Equal("Connector.EgressMetadataBlocked", localhostTrailingDotBlocked.RejectionCode);
    }

    [Fact]
    public void MinimizeAndRedactOutboundMetadataDropsDisallowedAndRedactsSecrets()
    {
        var sut = new ConnectorEgressPolicy(NullLogger<ConnectorEgressPolicy>.Instance);
        var input = new Dictionary<string, string?>
        {
            ["tenantId"] = TenantId.ToString(),
            ["externalAccountId"] = "acct_1",
            ["accessToken"] = "tok_secret_value",
            ["notes"] = "sk_live_should_never_leak",
            ["liveKeyValue"] = "sc_live_secret_value",
            ["embeddedSecretNote"] = "prefix ghp_embeddedtoken suffix",
            ["encryptedValue"] = "enc:ciphertextpayload",
            ["unlistedInternalPii"] = "ssn-123-45",
        };
        var allowed = new HashSet<string>(
            [
                "tenantId",
                "externalAccountId",
                "accessToken",
                "notes",
                "liveKeyValue",
                "embeddedSecretNote",
                "encryptedValue",
            ],
            StringComparer.OrdinalIgnoreCase
        );

        var output = sut.MinimizeAndRedactOutboundMetadata(input, allowed);

        Assert.Equal(TenantId.ToString(), output["tenantId"]);
        Assert.Equal("acct_1", output["externalAccountId"]);
        Assert.Equal("[REDACTED]", output["accessToken"]);
        Assert.Equal("[REDACTED]", output["notes"]);
        Assert.Equal("[REDACTED]", output["liveKeyValue"]);
        Assert.Equal("[REDACTED]", output["embeddedSecretNote"]);
        Assert.Equal("[REDACTED]", output["encryptedValue"]);
        Assert.False(output.ContainsKey("unlistedInternalPii"));
    }

    [Fact]
    public void ValidateUntrustedJsonResponseRejectsOversizedMalformedNonObjectAndAccountMismatch()
    {
        var sut = new ConnectorEgressPolicy(NullLogger<ConnectorEgressPolicy>.Instance);

        var oversized = sut.ValidateUntrustedJsonResponse("{\"ok\":true}", maxResponseBytes: 4);
        var malformed = sut.ValidateUntrustedJsonResponse("{broken");
        var nonObject = sut.ValidateUntrustedJsonResponse("[1,2,3]");
        var mismatch = sut.ValidateUntrustedJsonResponse(
            "{\"accountId\":\"acct_other\",\"status\":\"paid\"}",
            expectedExternalAccountId: "acct_expected",
            accountIdPropertyName: "accountId"
        );
        var missingClaim = sut.ValidateUntrustedJsonResponse(
            "{\"status\":\"paid\"}",
            expectedExternalAccountId: "acct_expected",
            accountIdPropertyName: "accountId"
        );
        var duplicateKeySmuggle = sut.ValidateUntrustedJsonResponse(
            "{\"accountId\":\"acct_expected\",\"ACCOUNTID\":\"acct_attacker\"}",
            expectedExternalAccountId: "acct_expected",
            accountIdPropertyName: "accountId"
        );
        var defaultCandidateDuplicateKeySmuggle = sut.ValidateUntrustedJsonResponse(
            "{\"accountId\":\"acct_expected\",\"accountid\":\"acct_attacker\"}",
            expectedExternalAccountId: "acct_expected"
        );
        var valid = sut.ValidateUntrustedJsonResponse(
            "{\"accountId\":\"acct_expected\",\"status\":\"paid\"}",
            expectedExternalAccountId: "acct_expected",
            accountIdPropertyName: "accountId"
        );

        Assert.False(duplicateKeySmuggle.IsValid);
        Assert.Equal("Connector.ResponseDuplicateAccountClaim", duplicateKeySmuggle.RejectionCode);
        Assert.False(defaultCandidateDuplicateKeySmuggle.IsValid);
        Assert.Equal("Connector.ResponseDuplicateAccountClaim", defaultCandidateDuplicateKeySmuggle.RejectionCode);

        Assert.False(oversized.IsValid);
        Assert.Equal("Connector.ResponseTooLarge", oversized.RejectionCode);

        Assert.False(malformed.IsValid);
        Assert.Equal("Connector.ResponseMalformedJson", malformed.RejectionCode);

        Assert.False(nonObject.IsValid);
        Assert.Equal("Connector.ResponseNotJsonObject", nonObject.RejectionCode);

        Assert.False(mismatch.IsValid);
        Assert.Equal("Connector.ResponseAccountMismatch", mismatch.RejectionCode);

        Assert.False(missingClaim.IsValid);
        Assert.Equal("Connector.ResponseAccountClaimMissing", missingClaim.RejectionCode);

        Assert.True(valid.IsValid);
        Assert.Null(valid.RejectionCode);
    }

    private static ConnectionLifecycleCoordinator CreateLifecycleSut() =>
        new(new FixedTimeProvider(BaseNow));

    private static ConnectionStateSnapshot Snapshot(
        ConnectionLifecycleState lifecycle = ConnectionLifecycleState.Active,
        ConnectionAuthState auth = ConnectionAuthState.Authorized,
        ConnectionHealthStatus health = ConnectionHealthStatus.Healthy,
        string externalAccountId = "acct_default",
        DateTimeOffset? observedAtUtc = null,
        TimeSpan? freshnessTtl = null,
        ConnectionHealthFailureCategory failureCategory = ConnectionHealthFailureCategory.None
    ) =>
        new(
            ConnectionId,
            TenantId,
            "stripe",
            externalAccountId,
            lifecycle,
            auth,
            new ConnectionHealthObservation(
                health,
                observedAtUtc ?? BaseNow,
                freshnessTtl ?? TimeSpan.FromMinutes(5),
                failureCategory
            ),
            BaseNow
        );

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
