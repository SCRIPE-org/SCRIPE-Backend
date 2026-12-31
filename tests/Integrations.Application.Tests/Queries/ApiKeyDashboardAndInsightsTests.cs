using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Integrations.Application.Queries;
using Integrations.Application.Services;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Integrations.Domain.Services;
using NSubstitute;

namespace Integrations.Application.Tests.Queries;

/// <summary>
/// Verifies dashboard summary rollups, gap-filled trends with live today overlay,
/// redacted AuditTimeline filtering, and FLS side-channel-free deterministic SecurityPosture.
/// </summary>
public sealed class ApiKeyDashboardAndInsightsTests
{
    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }

    private readonly DateTime _now = new(2026, 12, 31, 14, 0, 0, DateTimeKind.Utc);
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IApiKeyInsightsRepository _repo = Substitute.For<IApiKeyInsightsRepository>();
    private readonly IApiKeyCounterStore _counterStore = Substitute.For<IApiKeyCounterStore>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAuditLogRepository _auditRepo = Substitute.For<IAuditLogRepository>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly IRestrictedFieldsResolver _flsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    public ApiKeyDashboardAndInsightsTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => $"enc:{x.Arg<Guid>():D}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(x =>
            {
                var raw = x.Arg<string>();
                if (raw.StartsWith("enc:", StringComparison.Ordinal))
                    raw = raw[4..];
                return Guid.TryParse(raw, out var g) ? g : null;
            });
        _flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task DashboardSummaryComputesKpisLiveOverlayDeltaAndGracefulCounterFallback()
    {
        var activeKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Active Near Limit",
            Prefix = "1111aaaa",
            Scopes = "venue.read",
            MonthlyQuota = 100,
            AlertThresholdPercent = 80,
            QuotaResetDay = 1,
            Environment = ApiKeyEnvironment.Production,
            CreatedAt = _now.AddDays(-20),
        };
        var expiredKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Expired Key",
            Prefix = "2222bbbb",
            Scopes = "venue.read",
            ExpiresAt = _now.AddDays(-1),
            Environment = ApiKeyEnvironment.Production,
            CreatedAt = _now.AddDays(-50),
        };
        var revokedKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Revoked Key",
            Prefix = "3333cccc",
            Scopes = "venue.read",
            RevokedAt = _now.AddDays(-5),
            Environment = ApiKeyEnvironment.Production,
            CreatedAt = _now.AddDays(-40),
        };

        _repo.GetTenantKeysAsync(_tenantId, ApiKeyEnvironment.Production, Arg.Any<CancellationToken>())
            .Returns([activeKey, expiredKey, revokedKey]);

        var today = DateOnly.FromDateTime(_now);
        _repo.GetDailyStatsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateOnly>(),
                today,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                [
                    // Previous 7-day period = 100 requests
                    new ApiKeyDailyStats
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = activeKey.Id,
                        TenantId = _tenantId,
                        Date = today.AddDays(-8),
                        TotalHits = 100,
                        SuccessHits = 95,
                        FailureHits = 5,
                        AvgResponseTimeMs = 20,
                    },
                    // Current 7-day period = 120 + live today 30 (replacing stale 10) = 150
                    new ApiKeyDailyStats
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = activeKey.Id,
                        TenantId = _tenantId,
                        Date = today.AddDays(-2),
                        TotalHits = 120,
                        SuccessHits = 110,
                        FailureHits = 10,
                        AvgResponseTimeMs = 40,
                    },
                    new ApiKeyDailyStats
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = activeKey.Id,
                        TenantId = _tenantId,
                        Date = today,
                        TotalHits = 10,
                        SuccessHits = 10,
                        FailureHits = 0,
                        AvgResponseTimeMs = 10,
                    },
                ]
            );

        _repo.GetUsageAggregatesByDayAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([new ApiKeyUsageDayAggregate(activeKey.Id, today, 30, 27, 3, 50)]);

        // Force counter outage to prove graceful DB fallback on dashboard reads.
        _counterStore
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<long?>(_ => throw new ApiKeyCounterUnavailableException("Redis down"));
        _repo.GetNonBlockedUsageCountsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, long> { [activeKey.Id] = 85L });

        var handler = new GetApiKeyDashboardSummaryQueryHandler(
            _repo,
            _counterStore,
            _idEncryption,
            new FixedTimeProvider(_now)
        );

        var result = await handler.Handle(
            new GetApiKeyDashboardSummaryQuery(_tenantId, Days: 7, ApiKeyEnvironment.Production),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var s = result.Value;
        s.TotalKeys.Should().Be(3);
        s.ActiveKeys.Should().Be(1);
        s.ExpiredKeys.Should().Be(1);
        s.RevokedKeys.Should().Be(1);
        s.ActiveSharePct.Should().Be(33.3);
        s.NearLimitCount.Should().Be(1);
        s.NearLimitKeyIds.Should().Equal([$"enc:{activeKey.Id:D}"]);
        s.TotalRequestsPeriod.Should().Be(150);
        s.PreviousPeriodRequests.Should().Be(100);
        s.DeltaPct.Should().Be(50.0);
        s.DailyTrend.Count.Should().Be(7);
        s.DailyTrend[^1].Requests.Should().Be(30);
        s.TopKeys[0].SharePct.Should().Be(100.0);
        s.TopKeys[0].IsNearLimit.Should().BeTrue();
    }

    [Fact]
    public async Task DashboardSummaryReturnsNullDeltaWhenPreviousPeriodIsZero()
    {
        _repo.GetTenantKeysAsync(_tenantId, null, Arg.Any<CancellationToken>()).Returns([]);
        _repo.GetDailyStatsAsync(_tenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _repo.GetUsageAggregatesByDayAsync(_tenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var handler = new GetApiKeyDashboardSummaryQueryHandler(
            _repo,
            _counterStore,
            _idEncryption,
            new FixedTimeProvider(_now)
        );

        var result = await handler.Handle(
            new GetApiKeyDashboardSummaryQuery(_tenantId, Days: 30),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DeltaPct.Should().BeNull();
        result.Value.DailyTrend.Count.Should().Be(30);
    }

    [Fact]
    public async Task InsightsReturns404AcrossTenantsWithZeroAuditOrUsageLeaks()
    {
        var foreignKeyId = Guid.NewGuid();
        _repo.GetKeyByIdAsync(_tenantId, foreignKeyId, Arg.Any<CancellationToken>())
            .Returns((ApiKey?)null);

        var handler = new GetApiKeyInsightsQueryHandler(
            _repo,
            _counterStore,
            _idEncryption,
            _auditRepo,
            _userReader,
            _flsResolver,
            new FixedTimeProvider(_now)
        );

        var result = await handler.Handle(
            new GetApiKeyInsightsQuery($"enc:{foreignKeyId:D}", _tenantId, 30),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Contain("NotFound");
        await _repo.DidNotReceive()
            .GetRecentUsageLogsAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _auditRepo.DidNotReceive()
            .GetPagedAsync(Arg.Any<AuditLogFilter>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InsightsRedactsAuditTimelineAndEnforcesFlsUnionAcrossEmailIpAndPosture()
    {
        var keyId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = _tenantId,
            Name = "Hardened Key",
            Prefix = "abcd1234",
            KeyHash = "secret-hash",
            Scopes = "venue.read,booking.read",
            ExpiresAt = _now.AddDays(60),
            IpWhitelist = "192.0.2.10",
            RateLimitPerMinute = 100,
            MonthlyQuota = 50000,
            AllowedOrigins = "https://portal.club.eg",
            OwnerUserId = ownerId,
            CreatedBy = ownerId,
            CreatedAt = _now.AddDays(-10),
        };

        _repo.GetKeyByIdAsync(_tenantId, keyId, Arg.Any<CancellationToken>()).Returns(key);
        _repo.GetDailyStatsAsync(_tenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _repo.GetUsageAggregatesByDayAsync(_tenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _repo.GetRecentUsageLogsAsync(_tenantId, keyId, 20, Arg.Any<CancellationToken>())
            .Returns(
                [
                    new ApiKeyUsageLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = keyId,
                        TenantId = _tenantId,
                        Endpoint = "/api/v1/venues",
                        Method = "GET",
                        StatusCode = 200,
                        ResponseTimeMs = 24,
                        IpAddress = "198.51.100.5",
                        RequestedAt = _now.AddMinutes(-2),
                    },
                ]
            );
        _repo.GetScopeChangesAsync(_tenantId, keyId, 25, Arg.Any<CancellationToken>()).Returns([]);
        _repo.GetBlockedUsageCountAsync(_tenantId, keyId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0);
        _repo.GetNonBlockedUsageCountAsync(_tenantId, keyId, Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(10);

        AuditLogFilter? capturedFilter = null;
        _auditRepo
            .GetPagedAsync(
                Arg.Do<AuditLogFilter>(f => capturedFilter = f),
                1,
                25,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(
                    [
                        new AuditLog
                        {
                            Id = Guid.NewGuid(),
                            EventType = "Update",
                            EntityType = "ApiKey",
                            EntityId = keyId.ToString("D"),
                            Username = "admin",
                            ChangedProperties = "Name,KeyHash,Prefix,IpWhitelist,AllowedOrigins,OwnerEmail,key_hash,ip_whitelist,allowed_origins,owner_email,Description",
                            OldValues = "{\"KeyHash\":\"TOP_SECRET\"}",
                            NewValues = "{\"Prefix\":\"SENSITIVE\"}",
                            UserAgent = "SecretAgent/1.0",
                            UserId = ownerId,
                            Timestamp = _now.AddHours(-1),
                        },
                    ],
                    1,
                    1,
                    25
                )
            );

        _userReader
            .GetByIdAsync(_tenantId, ownerId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new UserSummary(ownerId, _tenantId, "ahly.admin", "admin@ahly.eg"))
            );

        // Split restrictions across BOTH resources to prove union parity.
        _flsResolver
            .GetRestrictedFieldsAsync("apikeys", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["ipWhitelist", "ownerEmail"], StringComparer.OrdinalIgnoreCase));
        _flsResolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["ipAddress", "allowedOrigins"], StringComparer.OrdinalIgnoreCase));

        var handler = new GetApiKeyInsightsQueryHandler(
            _repo,
            _counterStore,
            _idEncryption,
            _auditRepo,
            _userReader,
            _flsResolver,
            new FixedTimeProvider(_now)
        );

        var result = await handler.Handle(
            new GetApiKeyInsightsQuery($"enc:{keyId:D}", _tenantId, 30),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedFilter.Should().NotBeNull();
        capturedFilter!.TenantIds.Should().Equal([_tenantId]);
        capturedFilter.EntityTypes.Should().Equal(["ApiKey"]);
        capturedFilter.EntityIds.Should().Equal([keyId.ToString("D")]);

        var entry = result.Value.AuditTimeline.Single();
        entry.EncryptedEventId.StartsWith("enc:", StringComparison.Ordinal).Should().BeTrue();
        entry.ChangedFieldNames.Should().Equal(["Name", "Description"]);
        entry.Summary.Should().NotContain("TOP_SECRET");
        entry.Summary.Should().NotContain("SENSITIVE");

        result.Value.RecentActivity.Single().IpAddress.Should().BeNull();
        result.Value.Owner!.Email.Should().BeNull();
        result.Value.SecurityPosture.Checks.First(c => c.Code == "ip_allowlist").Status.Should().Be("restricted");
        result.Value.SecurityPosture.Checks.First(c => c.Code == "allowed_origins").Status.Should().Be("restricted");
        result.Value.SecurityPosture.MaxScore.Should().Be(80);
    }

    [Fact]
    public void SecurityPostureNeverLeaksHiddenControlsViaScoreOrMaxScore()
    {
        var restricted = new HashSet<string>(
            ["expiresAt", "ipWhitelist", "scopes", "rateLimitPerMinute", "monthlyQuota", "allowedOrigins"],
            StringComparer.OrdinalIgnoreCase
        );

        var hardened = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Hardened",
            Scopes = "venue.read",
            ExpiresAt = _now.AddDays(90),
            IpWhitelist = "192.0.2.1",
            RateLimitPerMinute = 100,
            MonthlyQuota = 10000,
            AllowedOrigins = "https://app.club.eg",
            CreatedAt = _now.AddDays(-5),
        };
        var bare = new ApiKey
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Name = "Bare",
            Scopes = "*",
            ExpiresAt = null,
            IpWhitelist = null,
            RateLimitPerMinute = null,
            MonthlyQuota = null,
            AllowedOrigins = null,
            CreatedAt = _now.AddDays(-5),
        };

        var p1 = ApiKeySecurityPostureEvaluator.Evaluate(hardened, restricted, _now);
        var p2 = ApiKeySecurityPostureEvaluator.Evaluate(bare, restricted, _now);

        p1.Score.Should().Be(p2.Score);
        p1.MaxScore.Should().Be(p2.MaxScore);
        p1.MaxScore.Should().Be(25); // active_lifecycle (15) + rotation_freshness (10)
        p1.Grade.Should().Be(p2.Grade);
        p1.Checks.Select(c => (c.Code, c.Status)).ToArray().Should().Equal(p2.Checks.Select(c => (c.Code, c.Status)).ToArray());
        p1.Recommendations.Should().BeEmpty();
        p2.Recommendations.Should().BeEmpty();
    }
}
