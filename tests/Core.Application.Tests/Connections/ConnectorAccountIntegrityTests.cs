using Core.Application.Abstractions.Connections;
using Core.Application.Services.Connections;
using Microsoft.Extensions.Logging.Abstractions;

namespace Core.Application.Tests.Connections;

public sealed class ConnectorAccountIntegrityTests
{
    private readonly ConnectorEgressPolicy _policy = new(
        NullLogger<ConnectorEgressPolicy>.Instance
    );

    [Theory]
    [InlineData("acct_a")]
    [InlineData(" acct_A")]
    public void ReauthorizationRequiresExactBoundAccount(string returnedAccount)
    {
        var now = DateTimeOffset.UnixEpoch;
        var snapshot = new ConnectionStateSnapshot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "stripe",
            "acct_A",
            ConnectionLifecycleState.Paused,
            ConnectionAuthState.ReauthRequired,
            new ConnectionHealthObservation(
                ConnectionHealthStatus.Healthy,
                now,
                TimeSpan.FromMinutes(5),
                ConnectionHealthFailureCategory.None
            ),
            now
        );

        var result = new ConnectionLifecycleCoordinator().CompleteReauthorization(
            snapshot,
            returnedAccount
        );

        Assert.True(result.IsFailure);
        Assert.Equal("Connector.GovernedRelinkRequired", result.Error.Code);
    }

    [Fact]
    public async Task JournalReplaysSuccessOnlyForTheExactPinnedAccount()
    {
        var journal = new InMemoryConnectorOperationJournal();
        var intent = new ConnectorOperationRecord(
            Guid.NewGuid(),
            "stripe",
            Guid.NewGuid(),
            "acct_A",
            "read",
            null,
            ConnectorOperationSafety.SafeRead,
            ConnectorOperationExecutionStatus.PendingIntent,
            0,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch
        );
        Assert.True((await journal.RecordIntentBeforeCallAsync(intent)).IsSuccess);
        await journal.UpdateStateAsync(
            intent.TenantId,
            intent.OperationKey,
            ConnectorOperationExecutionStatus.Succeeded,
            1
        );

        var changed = await journal.RecordIntentBeforeCallAsync(
            intent with
            {
                ExternalAccountId = "acct_a",
            }
        );
        var original = await journal.RecordIntentBeforeCallAsync(intent);

        Assert.True(changed.IsFailure);
        Assert.Equal("Connector.OperationIdentityMismatch", changed.Error.Code);
        Assert.Equal(ConnectorOperationExecutionStatus.Succeeded, original.Value.Status);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"accountId":""}""")]
    [InlineData("""{"merchantId":"  "}""")]
    public void DefaultLookupRequiresANonBlankClaimWhenAccountIsExpected(string json)
    {
        var result = _policy.ValidateUntrustedJsonResponse(json, "acct_A");

        Assert.False(result.IsValid);
        Assert.Equal("Connector.ResponseAccountClaimMissing", result.RejectionCode);
    }

    [Theory]
    [InlineData("""{"accountId":"acct_a"}""", "accountId")]
    [InlineData("""{"accountId":"acct_A","merchantId":"acct_a"}""", null)]
    [InlineData("""{"account":" acct_A"}""", null)]
    public void EveryDiscoveredAccountMustMatchExactly(string json, string? name)
    {
        var result = _policy.ValidateUntrustedJsonResponse(json, "acct_A", name);

        Assert.False(result.IsValid);
        Assert.Equal("Connector.ResponseAccountMismatch", result.RejectionCode);
    }

    [Fact]
    public void DefaultLookupAcceptsMatchingAliasAndAllowsNoClaimWithoutAnExpectedAccount()
    {
        Assert.True(
            _policy.ValidateUntrustedJsonResponse("""{"merchantId":"acct_A"}""", "acct_A").IsValid
        );
        Assert.True(_policy.ValidateUntrustedJsonResponse("{}").IsValid);
    }

    [Theory]
    [InlineData("api_key")]
    [InlineData("X-Api-Key")]
    [InlineData("private.key")]
    public void AllowlistedCredentialNamesAreRedactedRegardlessOfSeparators(string field)
    {
        var metadata = new Dictionary<string, string?>
        {
            [field] = "opaque-value",
            ["trace-id"] = "trace",
        };
        var result = _policy.MinimizeAndRedactOutboundMetadata(
            metadata,
            new HashSet<string> { field, "trace-id" }
        );

        Assert.Equal("[REDACTED]", result[field]);
        Assert.Equal("trace", result["trace-id"]);
    }
}
