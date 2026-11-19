using System.Linq.Expressions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using NSubstitute;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyCommandsAndQueriesTests
{
    private readonly IRepository<ApiKey, Guid> _apiKeyRepo = Substitute.For<
        IRepository<ApiKey, Guid>
    >();
    private readonly IRepository<ApiKeyUsageLog, Guid> _usageLogRepo = Substitute.For<
        IRepository<ApiKeyUsageLog, Guid>
    >();
    private readonly IRepository<ApiKeyDailyStats, Guid> _dailyStatsRepo = Substitute.For<
        IRepository<ApiKeyDailyStats, Guid>
    >();
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo = Substitute.For<
        IRepository<ApiKeyScopeChangeLog, Guid>
    >();
    private readonly IIntegrationsUnitOfWork _unitOfWork =
        Substitute.For<IIntegrationsUnitOfWork>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    public ApiKeyCommandsAndQueriesTests()
    {
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => x.Arg<Guid>().ToString());
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(x =>
            {
                var s = x.Arg<string>();
                return Guid.TryParse(s, out var g) ? g : (Guid?)null;
            });
    }

    [Fact]
    public async Task Handle_CreateApiKey_ShouldGeneratePlainTextKeyAndHashSuccessfully()
    {
        // Arrange
        var command = new CreateApiKeyCommand(Guid.NewGuid(), "Test Key", "apikeys.view", 30);
        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.PlainTextKey.Should().StartWith("sc_live_");
        result.Value.Id.Should().NotBeNullOrEmpty();

        await _apiKeyRepo.Received(1).AddAsync(Arg.Any<ApiKey>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CreateApiKey_WithCustomQuotaAndSettings_ShouldMapPropertiesSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var command = new CreateApiKeyCommand(
            TenantId: tenantId,
            Name: "Custom Settings Key",
            Scopes: "apikeys.view",
            ExpiryDays: 90,
            Description: "Key for external analytics dashboard",
            RateLimitPerMinute: 250,
            MonthlyQuota: 50000,
            IpWhitelist: "192.168.1.5, 10.0.0.0/24"
        );
        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker
        );

        ApiKey? savedApiKey = null;
        await _apiKeyRepo.AddAsync(
            Arg.Do<ApiKey>(key => savedApiKey = key),
            Arg.Any<CancellationToken>()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        savedApiKey.Should().NotBeNull();
        savedApiKey!.Name.Should().Be("Custom Settings Key");
        savedApiKey.Description.Should().Be("Key for external analytics dashboard");
        savedApiKey.RateLimitPerMinute.Should().Be(250);
        savedApiKey.MonthlyQuota.Should().Be(50000);
        savedApiKey.IpWhitelist.Should().Be("192.168.1.5, 10.0.0.0/24");
    }

    [Fact]
    public async Task Handle_UpdateApiKey_ShouldModifyFieldsAndLogScopeChange_WhenScopesAreDifferent()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Old Name",
            Scopes = "apikeys.view",
            Prefix = "prefix",
            KeyHash = "hash",
        };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);

        var command = new UpdateApiKeyCommand(
            keyId.ToString(),
            tenantId,
            "New Name",
            "New Desc",
            "apikeys.view,apikeys.create",
            200,
            15,
            5000,
            15,
            90,
            "127.0.0.1",
            "user-123",
            "User Name"
        );

        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingKey.Name.Should().Be("New Name");
        existingKey.Description.Should().Be("New Desc");
        existingKey.Scopes.Should().Be("apikeys.view,apikeys.create");
        existingKey.RateLimitPerMinute.Should().Be(200);
        existingKey.BurstAllowancePercent.Should().Be(15);
        existingKey.MonthlyQuota.Should().Be(5000);
        existingKey.QuotaResetDay.Should().Be(15);
        existingKey.AlertThresholdPercent.Should().Be(90);
        existingKey.IpWhitelist.Should().Be("127.0.0.1");

        await _scopeLogRepo
            .Received(1)
            .AddAsync(
                Arg.Is<ApiKeyScopeChangeLog>(l =>
                    l.ApiKeyId == keyId
                    && l.PreviousScopes == "apikeys.view"
                    && l.NewScopes == "apikeys.view,apikeys.create"
                    && l.ChangedByUserId == "user-123"
                    && l.ChangedByUserName == "User Name"
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UpdateApiKey_ShouldLeaveIpWhitelistUntouched_WhenOmittedFromRequest()
    {
        // Regression test: IpWhitelist used to be assigned unconditionally
        // ("key.IpWhitelist = request.IpWhitelist; // null = allow all"), so any update
        // call that omitted it silently reset a configured allowlist back to "allow all".
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Old Name",
            Scopes = "apikeys.view",
            Prefix = "prefix",
            KeyHash = "hash",
            IpWhitelist = "203.0.113.10",
        };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);

        var command = new UpdateApiKeyCommand(
            KeyId: keyId.ToString(),
            TenantId: tenantId,
            Name: "New Name",
            Description: null,
            Scopes: null,
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: null,
            ChangedByUserId: "user-123",
            ChangedByUserName: "User Name"
        );

        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingKey.Name.Should().Be("New Name");
        existingKey.IpWhitelist.Should().Be("203.0.113.10");

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RotateApiKey_ShouldGenerateNewHashedSecretAndResetUsageTracking()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Rotate Test",
            Scopes = "apikeys.view",
            Prefix = "old_prefix",
            KeyHash = "old_hash",
            LastUsedAt = DateTime.UtcNow,
            LastUsedFromIp = "192.168.1.1",
        };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);
        var handler = new RotateApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var command = new RotateApiKeyCommand(keyId.ToString(), tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.PlainTextKey.Should().StartWith("sc_live_");
        existingKey.Prefix.Should().NotBe("old_prefix");
        existingKey.KeyHash.Should().NotBe("old_hash");
        existingKey.LastUsedAt.Should().BeNull();
        existingKey.LastUsedFromIp.Should().BeNull();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeleteApiKey_ShouldVerifyTenantAndCallDeleteRepositorySynchronously()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey { Id = keyId, TenantId = tenantId };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);

        _usageLogRepo
            .AsQueryable()
            .Returns(new TestAsyncEnumerable<ApiKeyUsageLog>(new List<ApiKeyUsageLog>()));
        _dailyStatsRepo
            .AsQueryable()
            .Returns(new TestAsyncEnumerable<ApiKeyDailyStats>(new List<ApiKeyDailyStats>()));
        _scopeLogRepo
            .AsQueryable()
            .Returns(
                new TestAsyncEnumerable<ApiKeyScopeChangeLog>(new List<ApiKeyScopeChangeLog>())
            );

        var handler = new DeleteApiKeyCommandHandler(
            _apiKeyRepo,
            _usageLogRepo,
            _dailyStatsRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );
        var command = new DeleteApiKeyCommand(keyId.ToString(), tenantId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _apiKeyRepo.Received(1).Delete(existingKey);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GetApiKeyStatsQuery_ShouldAssembleRealTimeRedisAndDbTelemetryCounters()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            RateLimitPerMinute = 150,
            MonthlyQuota = 10000,
            TotalHits = 100,
            TotalSuccessHits = 90,
            TotalFailureHits = 10,
            DailyStats = new List<ApiKeyDailyStats>(),
        };

        _apiKeyRepo.AsQueryable().Returns(new TestAsyncEnumerable<ApiKey>(new[] { existingKey }));
        // NSubstitute defaults unconfigured Task<string> calls to "", not null — stub every key to null
        // first so hits:*:total/success/failure/blocked miss cache and fall back to the DB-persisted
        // ApiKey counters (TotalHits=100, etc.), then override just the quota/rate-limit keys.
        _cache
            .GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);
        _cache
            .GetAsync<string>(
                Arg.Is<string>(k =>
                    k.StartsWith("quota:apikey:") || k.StartsWith("ratelimit:apikey:")
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns("1500");

        var handler = new GetApiKeyStatsQueryHandler(_apiKeyRepo, _cache, _idEncryption);
        var query = new GetApiKeyStatsQuery(keyId.ToString(), tenantId);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalHits.Should().Be(100);
        result.Value.SuccessRatePercent.Should().Be(90.0);
        result.Value.CurrentMonthHits.Should().Be(1500);
        result.Value.MonthlyQuotaUsedPercent.Should().Be(15.0); // (1500 / 10000) * 100
        result.Value.CurrentMinuteHits.Should().Be(1500);
    }

    // ApiKey.IsCurrentlyActive (formerly a `new`-shadowed `IsActive`) is a computed
    // revoked/expired status, deliberately distinct from the inherited, plain-stored
    // Entity<TId>.IsActive column (which defaults true and is never toggled for ApiKey).
    // These two tests pin the DTO-level `IsActive` field to the COMPUTED value for both
    // handlers that expose it, so a future re-introduction of the `new` shadow (or a
    // regression back to reading the wrong member) would fail loudly here instead of only
    // being reachable via the latent foot-gun the shadow created.

    [Fact]
    public async Task Handle_GetApiKeys_ShouldExposeComputedActiveStatus_NotRawStoredFlag()
    {
        // Arrange — neither key touches the inherited Entity<TId>.IsActive column (it stays
        // at its default `true`); only RevokedAt distinguishes them.
        var tenantId = Guid.NewGuid();
        var revokedKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Revoked Key",
            Scopes = "apikeys.view",
            Prefix = "revoked_",
            KeyHash = "hash-revoked",
            RevokedAt = DateTime.UtcNow.AddDays(-1),
        };
        var liveKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Live Key",
            Scopes = "apikeys.view",
            Prefix = "live_",
            KeyHash = "hash-live",
        };

        _apiKeyRepo
            .AsQueryable()
            .Returns(new TestAsyncEnumerable<ApiKey>(new[] { revokedKey, liveKey }));

        var handler = new GetApiKeysQueryHandler(_apiKeyRepo, _idEncryption);
        var query = new GetApiKeysQuery(tenantId, 1, 20);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Single(i => i.Name == "Revoked Key").IsActive.Should().BeFalse();
        result.Value.Items.Single(i => i.Name == "Live Key").IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_GetApiKeyById_ShouldExposeComputedActiveStatus_ReflectingExpiry()
    {
        // Arrange — expired (not revoked) key: the raw Entity<TId>.IsActive column stays
        // `true` (default, never set here); only ExpiresAt makes it computed-inactive.
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var expiredKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Expired Key",
            Scopes = "apikeys.view",
            Prefix = "expired_",
            KeyHash = "hash-expired",
            ExpiresAt = DateTime.UtcNow.AddDays(-1),
            ScopeChangeLogs = new List<ApiKeyScopeChangeLog>(),
        };

        _apiKeyRepo.AsQueryable().Returns(new TestAsyncEnumerable<ApiKey>(new[] { expiredKey }));

        var handler = new GetApiKeyByIdQueryHandler(_apiKeyRepo, _idEncryption);
        var query = new GetApiKeyByIdQuery(keyId.ToString(), tenantId);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsActive.Should().BeFalse();
    }
}

// --- EF Core Async Query Mock Helpers ---

public class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    public TestAsyncQueryProvider(IQueryProvider inner)
    {
        _inner = inner;
    }

    public IQueryable CreateQuery(Expression expression)
    {
        return new TestAsyncEnumerable<TEntity>(expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new TestAsyncEnumerable<TElement>(expression);
    }

    public object? Execute(Expression expression)
    {
        return _inner.Execute(expression);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        return _inner.Execute<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken)
    {
        var expectedResultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethods()
            .First(method =>
                method.Name == nameof(IQueryProvider.Execute) && method.IsGenericMethod
            )
            .MakeGenericMethod(expectedResultType)
            .Invoke(_inner, new[] { expression });

        return (TResult)
            typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, new[] { executionResult })!;
    }
}

public class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public TestAsyncEnumerable(IEnumerable<T> enumerable)
        : base(enumerable) { }

    public TestAsyncEnumerable(Expression expression)
        : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
}

public class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    public TestAsyncEnumerator(IEnumerator<T> inner)
    {
        _inner = inner;
    }

    public T Current => _inner.Current;

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> MoveNextAsync()
    {
        return ValueTask.FromResult(_inner.MoveNext());
    }
}
