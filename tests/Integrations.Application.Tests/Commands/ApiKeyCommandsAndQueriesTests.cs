using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using NSubstitute;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyCommandsAndQueriesTests
{
    private readonly IRepository<ApiKey, Guid> _apiKeyRepo = Substitute.For<
        IRepository<ApiKey, Guid>
    >();
    private readonly IApiKeyReadRepository _apiKeyReadRepo =
        Substitute.For<IApiKeyReadRepository>();
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo = Substitute.For<
        IRepository<ApiKeyScopeChangeLog, Guid>
    >();
    private readonly IIntegrationsUnitOfWork _unitOfWork =
        Substitute.For<IIntegrationsUnitOfWork>();
    private readonly IApiKeyCounterStore _counterStore = Substitute.For<IApiKeyCounterStore>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly Guid _issuerTenant = Guid.NewGuid();
    private readonly IFeatureChecker _featureChecker =
        Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
    private readonly TenantCredentialUsage _usage;

    public ApiKeyCommandsAndQueriesTests()
    {
        var actor = Substitute.For<ICurrentUser>();
        actor.TenantId.Returns(_issuerTenant);
        var locks = Substitute.For<IDistributedLock>();
        var lease = Substitute.For<IAsyncDisposable>();
        locks.AcquireAsync(default!, default, default, default).ReturnsForAnyArgs(lease);
        _usage = new TenantCredentialUsage(actor, locks: locks);
        ((ITenantCredentialLimitSource)_featureChecker)
            .GetCredentialLimitAsync(_issuerTenant, default)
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

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public async Task CreationExpiryRejectsUnusableDatesBeforeSaving(int days)
    {
        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _usage
        );
        var command = new CreateApiKeyCommand(_issuerTenant, "Test", "apikeys.view", days);

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ApiKey.InvalidExpiryDays");
        await _apiKeyRepo.DidNotReceive().AddAsync(Arg.Any<ApiKey>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _idEncryption.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(366)]
    public async Task CreationExpiryUsesTheIssueInstantWhenSpecified(int? days)
    {
        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _usage
        );
        var command = new CreateApiKeyCommand(_issuerTenant, "Test", "apikeys.view", days);
        ApiKey? saved = null;
        await _apiKeyRepo.AddAsync(Arg.Do<ApiKey>(key => saved = key), Arg.Any<CancellationToken>());

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        DateTime? expected = days is int count ? saved.CreatedAt.AddDays(count) : null;
        saved.ExpiresAt.Should().Be(expected);
    }

    [Fact]
    public void IssuanceResultKeepsCredentialOutOfDiagnosticsAndPreservesWireContract()
    {
        const string credential = "synthetic-credential";
        const string id = "synthetic-record-id";
        var receipt = new CreateApiKeyResult(credential, id);

        var diagnostic = $"{receipt}";
        diagnostic.Contains(credential, StringComparison.Ordinal).Should().BeFalse();
        diagnostic.Contains(id, StringComparison.Ordinal).Should().BeFalse();

        var wire = JsonSerializer.SerializeToElement(receipt, JsonSerializerOptions.Web);
        wire.GetProperty("plainTextKey").GetString().Should().Be(credential);
        wire.GetProperty("id").GetString().Should().Be(id);
        wire.EnumerateObject().Count().Should().Be(2);
    }

    [Fact]
    public async Task Handle_CreateApiKey_ShouldGeneratePlainTextKeyAndHashSuccessfully()
    {
        // Arrange
        var command = new CreateApiKeyCommand(_issuerTenant, "Test Key", "apikeys.view", 30);
        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _usage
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
        var tenantId = _issuerTenant;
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
            _featureChecker,
            _usage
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
    public async Task Handle_UpdateApiKey_ShouldModifyFieldsAndLogScopeChange_WhenScopesAreNarrowed()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Old Name",
            Scopes = "apikeys.view,apikeys.create",
            Prefix = "prefix",
            KeyHash = "hash",
        };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);

        var command = new UpdateApiKeyCommand(
            keyId.ToString(),
            tenantId,
            "New Name",
            "New Desc",
            "apikeys.view",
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
        existingKey.Scopes.Should().Be("apikeys.view");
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
                    && l.PreviousScopes == "apikeys.view,apikeys.create"
                    && l.NewScopes == "apikeys.view"
                    && l.ChangedByUserId == "user-123"
                    && l.ChangedByUserName == "User Name"
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void ExpiryIncludesTheUtcDeadline(long offsetTicks, bool expired)
    {
        var deadline = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var key = new ApiKey { ExpiresAt = deadline };
        var instant = deadline.AddTicks(offsetTicks);

        key.IsExpiredAt(instant).Should().Be(expired);
        key.ExpiresAt = null;
        key.IsExpiredAt(instant).Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false, ErrorType.Validation)]
    [InlineData(true, false, ErrorType.Validation)]
    [InlineData(true, true, ErrorType.NotFound)]
    public async Task ExpiredKeyRejectsEditsBeforeChangingSettingsOrScopeHistory(
        bool editScopes,
        bool foreignTenant,
        ErrorType expectedError
    )
    {
        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Name = "Reporting",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            Scopes = "apikeys.view,webhooks.view",
            IpWhitelist = "192.0.2.1",
            RateLimitPerMinute = 50,
        };
        _apiKeyRepo.GetByIdAsync(key.Id, Arg.Any<CancellationToken>()).Returns(key);
        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );
        var command = new UpdateApiKeyCommand(
            key.Id.ToString(),
            foreignTenant ? Guid.NewGuid() : key.TenantId,
            Name: "Renamed",
            Description: null,
            Scopes: editScopes ? "webhooks.view" : null,
            RateLimitPerMinute: 60,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: "192.0.2.2",
            ChangedByUserId: Guid.NewGuid().ToString(),
            ChangedByUserName: "Editor"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(expectedError);
        key.Name.Should().Be("Reporting");
        key.Scopes.Should().Be("apikeys.view,webhooks.view");
        key.RateLimitPerMinute.Should().Be(50);
        key.IpWhitelist.Should().Be("192.0.2.1");
        _scopeLogRepo.ReceivedCalls().Should().BeEmpty();
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_RotateApiKey_ShouldGenerateNewHashedSecretAndResetUsageTracking(
        bool hasExpiry
    )
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        DateTime? expiry = hasExpiry ? DateTime.UtcNow.AddDays(1) : null;
        _idEncryption.Encrypt(keyId).Returns("encoded-rotation-id");
        var existingKey = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            Name = "Rotate Test",
            ExpiresAt = expiry,
            MonthlyQuota = 100,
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
        result.Value.Id.Should().Be("encoded-rotation-id");
        existingKey.Id.Should().Be(keyId);
        existingKey.TenantId.Should().Be(tenantId);
        existingKey.Scopes.Should().Be("apikeys.view");
        existingKey.ExpiresAt.Should().Be(expiry);
        existingKey.MonthlyQuota.Should().Be(100);
        existingKey.Prefix.Should().NotBe("old_prefix");
        existingKey.KeyHash.Should().NotBe("old_hash");
        existingKey.LastUsedAt.Should().BeNull();
        existingKey.LastUsedFromIp.Should().BeNull();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, false, false, ErrorType.Validation)]
    [InlineData(false, true, false, ErrorType.Validation)]
    [InlineData(true, true, true, ErrorType.NotFound)]
    [InlineData(false, false, true, ErrorType.NotFound)]
    public async Task RotateApiKeyRejectsInactiveOrForeignKeysBeforeMutation(
        bool expired,
        bool revoked,
        bool foreignTenant,
        ErrorType expectedError
    )
    {
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        var expiry = now.AddDays(expired ? -1 : 1);
        DateTime? revokedAt = revoked ? now.AddHours(-1) : null;
        var lastUse = now.AddDays(-2);
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = tenantId,
            ExpiresAt = expiry,
            RevokedAt = revokedAt,
            Scopes = "apikeys.view",
            KeyHash = "original_hash",
            Prefix = "original",
            LastUsedAt = lastUse,
            LastUsedFromIp = "192.0.2.1",
        };
        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(key);
        var handler = new RotateApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var command = new RotateApiKeyCommand(
            keyId.ToString(),
            foreignTenant ? Guid.NewGuid() : tenantId
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(expectedError);
        key.KeyHash.Should().Be("original_hash");
        key.Prefix.Should().Be("original");
        key.LastUsedAt.Should().Be(lastUse);
        key.LastUsedFromIp.Should().Be("192.0.2.1");
        key.ExpiresAt.Should().Be(expiry);
        key.RevokedAt.Should().Be(revokedAt);
        key.Scopes.Should().Be("apikeys.view");
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
        _idEncryption.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Fact]
    public async Task RevocationPreventsRotationAndPreservesTheFirstRevocation()
    {
        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Name = "Workload",
            Scopes = "apikeys.view",
            Prefix = "original",
            KeyHash = "original_hash",
            LastUsedAt = DateTime.UtcNow.AddHours(-1),
        };
        var lastUse = key.LastUsedAt;
        var id = key.Id.ToString();
        _apiKeyRepo.GetByIdAsync(key.Id, Arg.Any<CancellationToken>()).Returns(key);
        var revoke = new RevokeApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var rotate = new RotateApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var command = new RevokeApiKeyCommand(key.TenantId, id);

        key.IsCurrentlyActive.Should().BeTrue();
        var first = await revoke.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        key.IsCurrentlyActive.Should().BeFalse();
        key.RevokedAt.Should().NotBeNull();
        var revokedAt = key.RevokedAt;
        var modifiedAt = key.ModifiedAt;
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        var repeated = await revoke.Handle(command, CancellationToken.None);
        var rotation = await rotate.Handle(
            new RotateApiKeyCommand(id, key.TenantId),
            CancellationToken.None
        );

        repeated.IsFailure.Should().BeTrue();
        repeated.Error.Type.Should().Be(ErrorType.Validation);
        rotation.IsFailure.Should().BeTrue();
        rotation.Error.Type.Should().Be(ErrorType.Validation);
        key.RevokedAt.Should().Be(revokedAt);
        key.ModifiedAt.Should().Be(modifiedAt);
        key.IsCurrentlyActive.Should().BeFalse();
        key.LastUsedAt.Should().Be(lastUse);
        key.KeyHash.Should().Be("original_hash");
        key.Prefix.Should().Be("original");
        key.Scopes.Should().Be("apikeys.view");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevocationConcealsForeignKeysRegardlessOfCurrentState(bool alreadyRevoked)
    {
        DateTime? revokedAt = alreadyRevoked ? DateTime.UtcNow.AddDays(-1) : null;
        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            RevokedAt = revokedAt,
        };
        var modifiedAt = key.ModifiedAt;
        _apiKeyRepo.GetByIdAsync(key.Id, Arg.Any<CancellationToken>()).Returns(key);
        var handler = new RevokeApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var command = new RevokeApiKeyCommand(Guid.NewGuid(), key.Id.ToString());

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        key.RevokedAt.Should().Be(revokedAt);
        key.ModifiedAt.Should().Be(modifiedAt);
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DeleteApiKey_ShouldVerifyTenantAndCallDeleteRepositorySynchronously()
    {
        // Arrange
        var keyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingKey = new ApiKey { Id = keyId, TenantId = tenantId };

        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(existingKey);

        _apiKeyReadRepo
            .GetAllUsageLogsForKeyAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ApiKeyUsageLog>());
        _apiKeyReadRepo
            .GetAllDailyStatsForKeyAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ApiKeyDailyStats>());
        _apiKeyReadRepo
            .GetAllScopeChangesForKeyAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ApiKeyScopeChangeLog>());

        var handler = new DeleteApiKeyCommandHandler(
            _apiKeyRepo,
            Substitute.For<IRepository<ApiKeyUsageLog, Guid>>(),
            Substitute.For<IRepository<ApiKeyDailyStats, Guid>>(),
            _scopeLogRepo,
            _apiKeyReadRepo,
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

        _apiKeyReadRepo
            .GetByIdWithDailyStatsAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(existingKey);
        // NSubstitute defaults unconfigured Task<long?> calls to null — stub quota/rate-limit keys
        // while leaving hits:*:total/success/failure/blocked missing so they fall back to DB counts.
        _counterStore
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((long?)null);
        _counterStore
            .GetAsync(
                Arg.Is<string>(k =>
                    k.StartsWith("quota:apikey:") || k.StartsWith("ratelimit:apikey:")
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(1500L);

        var handler = new GetApiKeyStatsQueryHandler(_apiKeyReadRepo, _counterStore, _idEncryption);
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

    public static TheoryData<string, long?> InvalidUsageCounters()
    {
        var cases = new TheoryData<string, long?>();
        foreach (var counter in new[] { "month", "minute", "total", "success", "failure", "blocked" })
        foreach (var invalid in new long?[] { null, -1L })
            cases.Add(counter, invalid);
        return cases;
    }

    [Theory]
    [MemberData(nameof(InvalidUsageCounters))]
    public async Task GetApiKeyStatsQueryRecoversOnlyTheInvalidCounter(string counter, long? invalid)
    {
        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            MonthlyQuota = 100,
            RateLimitPerMinute = 20,
            TotalHits = 100,
            TotalSuccessHits = 80,
            TotalFailureHits = 20,
        };
        _apiKeyReadRepo.GetByIdWithDailyStatsAsync(key.Id).Returns(key);
        DateTime start = default;
        DateTime end = default;
        _apiKeyReadRepo
            .CountNonBlockedUsageInRangeAsync(
                key.Id,
                Arg.Do<DateTime>(value => start = value),
                Arg.Do<DateTime>(value => end = value)
            )
            .Returns(25L);
        _apiKeyReadRepo.CountBlockedUsageAsync(key.Id).Returns(6L);
        var cached = new Dictionary<string, long?>
        {
            ["month"] = 50L,
            ["minute"] = 5L,
            ["total"] = 200L,
            ["success"] = 100L,
            ["failure"] = 100L,
            ["blocked"] = 12L,
        };
        cached[counter] = invalid;
        _counterStore
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var name = call.Arg<string>();
                if (name.StartsWith($"quota:apikey:{key.Id}:", StringComparison.Ordinal))
                    return cached["month"];
                if (name.StartsWith($"ratelimit:apikey:{key.Id}:", StringComparison.Ordinal))
                    return cached["minute"];
                return cached[name.Split(':')[^1]];
            });
        var handler = new GetApiKeyStatsQueryHandler(_apiKeyReadRepo, _counterStore, _idEncryption);
        var query = new GetApiKeyStatsQuery(key.Id.ToString(), key.TenantId);

        var before = DateTime.UtcNow;
        var result = await handler.Handle(query, CancellationToken.None);
        var after = DateTime.UtcNow;

        result.IsSuccess.Should().BeTrue();
        var stats = result.Value;
        stats.CurrentMonthHits.Should().Be(counter == "month" ? 25L : 50L);
        stats.MonthlyQuotaUsedPercent.Should().Be(counter == "month" ? 25.0 : 50.0);
        stats.CurrentMinuteHits.Should().Be(counter == "minute" ? 0L : 5L);
        stats.RateLimitUsedPercent.Should().Be(counter == "minute" ? 0.0 : 25.0);
        stats.TotalHits.Should().Be(counter == "total" ? 100L : 200L);
        stats.TotalSuccessHits.Should().Be(counter == "success" ? 80L : 100L);
        stats.TotalFailureHits.Should().Be(counter == "failure" ? 20L : 100L);
        stats.BlockedHits.Should().Be(counter == "blocked" ? 6L : 12L);
        stats.SuccessRatePercent.Should().Be(counter == "total" ? 100.0 : counter == "success" ? 40.0 : 50.0);
        await _apiKeyReadRepo
            .Received(counter == "blocked" ? 1 : 0)
            .CountBlockedUsageAsync(key.Id);
        await _apiKeyReadRepo
            .Received(counter == "month" ? 1 : 0)
            .CountNonBlockedUsageInRangeAsync(key.Id, Arg.Any<DateTime>(), Arg.Any<DateTime>());
        if (counter == "month")
        {
            start.Kind.Should().Be(DateTimeKind.Utc);
            end.Kind.Should().Be(DateTimeKind.Utc);
            start.Day.Should().Be(1);
            start.TimeOfDay.Should().Be(TimeSpan.Zero);
            end.Should().Be(start.AddMonths(1));
            (start <= after && end > before).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetApiKeyStatsQueryHonorsCachedZeroOnlyWithinTheTenant(bool foreignTenant)
    {
        var key = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            TotalHits = 100,
            TotalSuccessHits = 80,
            TotalFailureHits = 20,
        };
        _apiKeyReadRepo.GetByIdWithDailyStatsAsync(key.Id).Returns(key);
        _counterStore.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(0L);
        var handler = new GetApiKeyStatsQueryHandler(_apiKeyReadRepo, _counterStore, _idEncryption);
        var query = new GetApiKeyStatsQuery(
            key.Id.ToString(),
            foreignTenant ? Guid.NewGuid() : key.TenantId
        );

        var result = await handler.Handle(query, CancellationToken.None);

        await _apiKeyReadRepo.DidNotReceiveWithAnyArgs().CountBlockedUsageAsync(default);
        await _apiKeyReadRepo
            .DidNotReceiveWithAnyArgs()
            .CountUsageInRangeAsync(default, default, default);
        if (foreignTenant)
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            _counterStore.ReceivedCalls().Should().BeEmpty();
            return;
        }
        result.IsSuccess.Should().BeTrue();
        var stats = result.Value;
        stats.CurrentMonthHits.Should().Be(0L);
        stats.CurrentMinuteHits.Should().Be(0L);
        stats.TotalHits.Should().Be(0L);
        stats.TotalSuccessHits.Should().Be(0L);
        stats.TotalFailureHits.Should().Be(0L);
        stats.BlockedHits.Should().Be(0L);
        stats.SuccessRatePercent.Should().Be(0.0);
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

        _apiKeyReadRepo
            .GetPagedByTenantAsync(tenantId, 1, 20, Arg.Any<CancellationToken>())
            .Returns((new[] { revokedKey, liveKey }, 2));

        var handler = new GetApiKeysQueryHandler(_apiKeyReadRepo, _idEncryption);
        var query = new GetApiKeysQuery(tenantId, 1, 20);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Single(i => i.Name == "Revoked Key").IsActive.Should().BeFalse();
        result.Value.Items.Single(i => i.Name == "Live Key").IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetApiKeyByIdHidesForeignKeyAndScopeHistoryLikeAMissingKey()
    {
        var keyId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var change = new ApiKeyScopeChangeLog
        {
            Id = Guid.NewGuid(),
            ApiKeyId = keyId,
            TenantId = owner,
            PreviousScopes = "apikeys.view,apikeys.create",
            NewScopes = "apikeys.view",
            ChangedByUserId = "owner-user",
            ChangedByUserName = "Owner Admin",
        };
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = owner,
            Name = "Owner Key",
            Scopes = change.NewScopes,
            Prefix = "owner_",
            KeyHash = "hash",
            ScopeChangeLogs = [change],
        };
        _apiKeyReadRepo
            .GetByIdWithScopeChangesAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(key);
        _apiKeyReadRepo
            .GetByIdWithScopeChangesAsync(missingId, Arg.Any<CancellationToken>())
            .Returns((ApiKey?)null);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound("apiKey").Returns("localized unavailable key");
        var handler = new GetApiKeyByIdQueryHandler(_apiKeyReadRepo, _idEncryption, localizer);
        var query = new GetApiKeyByIdQuery(keyId.ToString(), _issuerTenant);

        var foreign = await handler.Handle(query, CancellationToken.None);
        var missing = await handler.Handle(
            query with
            {
                KeyId = missingId.ToString(),
            },
            CancellationToken.None
        );

        missing.IsFailure.Should().BeTrue();
        missing.Error.Type.Should().Be(ErrorType.NotFound);
        missing.Error.Message.Should().Be("localized unavailable key");
        var invalid = await handler.Handle(query with { KeyId = "invalid" }, CancellationToken.None);
        invalid.Error.Should().Be(missing.Error);
        missing.ValueOrDefault.Should().BeNull();
        foreign.IsFailure.Should().BeTrue();
        foreign.Error.Should().Be(missing.Error);
        foreign.ValueOrDefault.Should().BeNull();

        var owned = await handler.Handle(query with { TenantId = owner }, CancellationToken.None);

        owned.IsSuccess.Should().BeTrue();
        owned.Value.Name.Should().Be(key.Name);
        var entry = owned.Value.ScopeChanges.Single();
        entry.PreviousScopes.Should().Be(change.PreviousScopes);
        entry.NewScopes.Should().Be(change.NewScopes);
        entry.ChangedByUserName.Should().Be(change.ChangedByUserName);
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

        _apiKeyReadRepo
            .GetByIdWithScopeChangesAsync(keyId, Arg.Any<CancellationToken>())
            .Returns(expiredKey);

        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound("apiKey").Returns("localized unavailable key");
        var handler = new GetApiKeyByIdQueryHandler(_apiKeyReadRepo, _idEncryption, localizer);
        var query = new GetApiKeyByIdQuery(keyId.ToString(), tenantId);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsActive.Should().BeFalse();
    }
}
