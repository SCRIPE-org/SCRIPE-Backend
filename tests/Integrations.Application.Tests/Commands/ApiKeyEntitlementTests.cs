using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyEntitlementTests
{
    private readonly IActiveApiKeyCountReader _keyCount =
        Substitute.For<IActiveApiKeyCountReader>();
    private readonly IActivePersonalTokenCountReader _tokenCount =
        Substitute.For<IActivePersonalTokenCountReader>();
    private readonly IQuotaCounterService _counters = Substitute.For<IQuotaCounterService>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IDistributedLock _locks = Substitute.For<IDistributedLock>();
    private readonly TestLease _lease = new();

    private sealed class TestLease : IAsyncDisposable
    {
        public bool FailOnRelease { get; set; }
        public int Releases { get; private set; }

        public ValueTask DisposeAsync()
        {
            Releases++;
            return FailOnRelease
                ? ValueTask.FromException(new TimeoutException())
                : ValueTask.CompletedTask;
        }
    }

    public ApiKeyEntitlementTests()
    {
        _locks
            .AcquireAsync(
                $"credentials:issue:{_tenantId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<TimeSpan>(),
                default
            )
            .Returns(_lease);
    }

    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IRepository<ApiKey, Guid> _keys = Substitute.For<IRepository<ApiKey, Guid>>();
    private readonly IIntegrationsUnitOfWork _work = Substitute.For<IIntegrationsUnitOfWork>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();

    [Fact]
    public async Task DisabledIntegrationsRejectsCreationBeforeQuotaLookup()
    {
        _features.IsEnabledAsync(_tenantId, "Integrations.Enabled", default).Returns(false);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Forbidden");
        await _features.Received(1).IsEnabledAsync(_tenantId, "Integrations.Enabled", default);
        await _features
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _keys.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task DisabledApiKeysSubFeatureRejectsCreationEvenWhenModuleIsEnabled()
    {
        _features.IsEnabledAsync(_tenantId, "Integrations.Enabled", default).Returns(true);
        _features
            .IsEnabledAsync(_tenantId, "Integrations.ApiKeys.Enabled", default)
            .Returns(false);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Forbidden");
        await _features.Received(1).IsEnabledAsync(_tenantId, "Integrations.Enabled", default);
        await _features
            .Received(1)
            .IsEnabledAsync(_tenantId, "Integrations.ApiKeys.Enabled", default);
        await _features
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _keys.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public async Task ExhaustedTenantQuotaRejectsCreationWithoutWriting(int limit, int used)
    {
        EnableIntegrations(limit, used);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ApiKey.QuotaExceeded");
        await AssertQuotaReadAsync(limit > 0);
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    public async Task UnverifiedNegativeLimitStopsBeforeCountingOrIssuingAKey(int limit)
    {
        EnableIntegrations(limit, used: 0);

        var result = await CreateAsync();

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.ServiceUnavailable);
        result.Error.Code.Should().Be("ApiKey.QuotaUnavailable");
        ErrorResponse.FromError(result.Error).StatusCode.Should().Be(503);
        await _features
            .Received(1)
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default);
        _keys.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task LastAvailableSlotAcceptsOneCredential()
    {
        EnableIntegrations(limit: 2, used: 1);

        var result = await CreateAsync();

        result.IsSuccess.Should().BeTrue();
        await AssertQuotaReadAsync(true);
        await _keys.Received(1).AddAsync(Arg.Is<ApiKey>(key => key.TenantId == _tenantId), default);
        await _work.Received(1).SaveChangesAsync(default);
    }

    [Fact]
    public async Task PersonalTokensAndKeysShareOneExpiryBoundaryAndLimit()
    {
        EnableIntegrations(limit: 3, used: 1);
        _tokenCount.CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default).Returns(2);

        var result = await CreateAsync();

        result.Error.Code.Should().Be("ApiKey.QuotaExceeded");
        var now = (DateTime)_keyCount.ReceivedCalls().Single().GetArguments()[1]!;
        now.Kind.Should().Be(DateTimeKind.Utc);
        await _tokenCount.Received(1).CountActiveAsync(_tenantId, now, default);
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task MissingSourceOrMismatchedTenantCannotCertifyCapacity(
        bool missing,
        bool mismatch
    )
    {
        EnableIntegrations(limit: 3, used: 0);

        var result = await CreateAsync(missing, mismatch);

        result.Error.Code.Should().Be("ApiKey.QuotaUnavailable");
        _keyCount.ReceivedCalls().Should().BeEmpty();
        _tokenCount.ReceivedCalls().Should().BeEmpty();
        await AssertNoIssuanceAsync();
    }

    [Theory]
    [InlineData(1, 0, 1, true)]
    [InlineData(3, 0, 0, true)]
    [InlineData(0, 2, 1, false)]
    [InlineData(1, 0, 0, false)]
    public async Task EnforcedUsageOverlapsActiveCountsButHoldsAndPoolLimitsStillApply(
        int used,
        int reserved,
        int remaining,
        bool allowed
    )
    {
        EnableIntegrations(limit: 3, used: 1);
        _tokenCount.CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default).Returns(1);
        _counters
            .GetQuotaStatusAsync(_tenantId, QuotaResourceTypes.ApiKey, default)
            .Returns(new QuotaStatusSnapshot(true, used, reserved, 3, remaining));

        var result = await CreateAsync();

        result.IsSuccess.Should().Be(allowed);
        if (!allowed)
            await AssertNoIssuanceAsync();
    }

    private sealed class CountReadException : System.Data.Common.DbException { }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CredentialReaderOutageStopsIssuanceAndReleasesLease(
        bool personalTokenReader,
        bool databaseFailure
    )
    {
        EnableIntegrations(limit: 5, used: 1);
        var failure = Task.FromException<int>(
            databaseFailure ? new CountReadException() : new TimeoutException()
        );
        if (personalTokenReader)
            _tokenCount.CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default).Returns(failure);
        else
            _keyCount.CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default).Returns(failure);

        var result = await CreateAsync();

        Assert.Equal(ErrorType.ServiceUnavailable, result.Error.Type);
        Assert.Equal("ApiKey.QuotaUnavailable", result.Error.Code);
        Assert.Equal(1, _lease.Releases);
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task CredentialReaderCancellationPropagatesAndReleasesLease()
    {
        EnableIntegrations(limit: 5, used: 1);
        _tokenCount
            .CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default)
            .Returns(Task.FromCanceled<int>(new CancellationToken(true)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateAsync());

        Assert.Equal(1, _lease.Releases);
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task UnexpectedCredentialReaderErrorPropagatesAndReleasesLease()
    {
        EnableIntegrations(limit: 5, used: 1);
        var failure = new InvalidOperationException();
        _keyCount
            .CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default)
            .Returns(Task.FromException<int>(failure));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync());

        Assert.Same(failure, thrown);
        Assert.Equal(1, _lease.Releases);
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task CounterOutageDoesNotReportCapacityOrIssue()
    {
        EnableIntegrations(limit: 3, used: 0);
        _counters
            .GetQuotaStatusAsync(_tenantId, QuotaResourceTypes.ApiKey, default)
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 0, 0, IsLookupFailure: true));

        var result = await CreateAsync();

        result.Error.Code.Should().Be("ApiKey.QuotaUnavailable");
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task ExhaustedSharedPoolRejectsEvenWithTenantCapacity()
    {
        EnableIntegrations(limit: 5, used: 0);
        _counters
            .GetQuotaStatusAsync(_tenantId, QuotaResourceTypes.ApiKey, default)
            .Returns(new QuotaStatusSnapshot(true, 0, 0, 5, 0, Guid.NewGuid(), 7, 7));

        var result = await CreateAsync();

        result.Error.Code.Should().Be("ApiKey.QuotaExceeded");
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task MissingFeatureAuthorityCannotGrantCapacity()
    {
        await using var admission = new TenantCredentialAdmission(_work);
        var denial = await admission.CheckAdditionalAsync(
            _tenantId,
            null,
            null,
            _counters,
            "ApiKey.QuotaExceeded",
            null,
            default
        );

        Assert.Equal("ApiKey.QuotaUnavailable", denial?.Code);
    }

    [Fact]
    public async Task LockTimeoutPreventsCountingAndIssuance()
    {
        EnableIntegrations(5, 0);
        _locks
            .AcquireAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromException<IAsyncDisposable>(new TimeoutException()));

        var result = await CreateAsync();

        Assert.Equal("ApiKey.QuotaUnavailable", result.Error.Code);
        Assert.Empty(_keyCount.ReceivedCalls());
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task OuterTransactionOwnsTheLeasePastHandlerReturn()
    {
        EnableIntegrations(5, 4);
        _work.HasActiveTransaction.Returns(true);
        IAsyncDisposable? deferred = null;
        _work
            .TryDeferDisposalUntilTransactionEnd(Arg.Do<IAsyncDisposable>(h => deferred = h))
            .Returns(true);

        var result = await CreateAsync();

        Assert.True(result.IsSuccess);
        Assert.NotNull(deferred);
        Assert.Equal(0, _lease.Releases);
        await deferred.DisposeAsync();
        Assert.Equal(1, _lease.Releases);
    }

    [Fact]
    public async Task FailedTransactionEnlistmentReleasesWithoutIssuing()
    {
        EnableIntegrations(5, 4);
        _work.HasActiveTransaction.Returns(true);
        _work.TryDeferDisposalUntilTransactionEnd(Arg.Any<IAsyncDisposable>()).Returns(false);

        var result = await CreateAsync();

        Assert.Equal("ApiKey.QuotaUnavailable", result.Error.Code);
        Assert.Equal(1, _lease.Releases);
        Assert.Empty(_keyCount.ReceivedCalls());
        await AssertNoIssuanceAsync();
    }

    [Fact]
    public async Task FailedSaveReleasesHandlerLeaseWithoutRetry()
    {
        EnableIntegrations(5, 4);
        _work
            .SaveChangesAsync(default)
            .Returns(Task.FromException<int>(new InvalidOperationException()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync());

        await _work.Received(1).SaveChangesAsync(default);
        Assert.Equal(1, _lease.Releases);
    }

    [Fact]
    public async Task ReleaseFailurePreservesTheOnlyIssuanceResponse()
    {
        EnableIntegrations(5, 4);
        _lease.FailOnRelease = true;

        var result = await CreateAsync();

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.PlainTextKey));
        await _work.Received(1).SaveChangesAsync(default);
        Assert.Equal(1, _lease.Releases);
    }

    [Fact]
    public async Task ReleaseFailurePreservesTheOriginalSaveError()
    {
        EnableIntegrations(5, 4);
        _lease.FailOnRelease = true;
        var failure = new InvalidOperationException();
        _work.SaveChangesAsync(default).Returns(Task.FromException<int>(failure));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync());

        Assert.Same(failure, thrown);
        Assert.Equal(1, _lease.Releases);
    }

    [Fact]
    public async Task CancelledWaitNeverAcquiresOrIssues()
    {
        EnableIntegrations(5, 4);
        _locks
            .AcquireAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromCanceled<IAsyncDisposable>(new CancellationToken(true)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateAsync());

        Assert.Empty(_keyCount.ReceivedCalls());
        Assert.Equal(0, _lease.Releases);
        await AssertNoIssuanceAsync();
    }

    private void EnableIntegrations(int limit, int used)
    {
        _features.IsEnabledAsync(_tenantId, "Integrations.Enabled", default).Returns(true);
        _features.IsEnabledAsync(_tenantId, "Integrations.ApiKeys.Enabled", default).Returns(true);
        _features
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default)
            .Returns(limit);
        _keyCount.CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default).Returns(used);
    }

    private Task<Result<CreateApiKeyResult>> CreateAsync(
        bool missing = false,
        bool mismatch = false
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.ClaimTenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        var gate = new FeatureCheckBehavior<CreateApiKeyCommand, Result<CreateApiKeyResult>>(
            _features,
            user,
            Substitute.For<ILocalizer>()
        );
        var context = mismatch ? Substitute.For<ICurrentUser>() : user;
        var usage = new TenantCredentialUsage(
            context,
            _keyCount,
            missing ? null : _tokenCount,
            _locks
        );
        var handler = new CreateApiKeyCommandHandler(
            _keys,
            _work,
            _ids,
            _features,
            usage,
            _counters
        );
        var command = new CreateApiKeyCommand(_tenantId, "Reporting", "apikeys.view", 30);
        return gate.Handle(command, () => handler.Handle(command, default), default);
    }

    private async Task AssertQuotaReadAsync(bool countExpected)
    {
        await _features
            .Received(1)
            .GetLimitAsync(_tenantId, "Integrations.ApiKeys.MaxPerTenant", default);
        await _keyCount
            .Received(countExpected ? 1 : 0)
            .CountActiveAsync(_tenantId, Arg.Any<DateTime>(), default);
    }

    private async Task AssertNoIssuanceAsync()
    {
        await _keys.DidNotReceive().AddAsync(Arg.Any<ApiKey>(), Arg.Any<CancellationToken>());
        await _work.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _ids.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }
}
