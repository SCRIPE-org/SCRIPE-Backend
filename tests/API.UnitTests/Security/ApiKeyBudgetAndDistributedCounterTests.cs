using System.Net;
using API.Extensions;
using API.Middleware;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Services;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;
using Integrations.Infrastructure;
using Integrations.Infrastructure.BackgroundJobs;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StackExchange.Redis;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies protective-first budget ordering, QuotaResetDay UTC rolling windows,
/// two-instance atomic counter contention, tenant lock isolation, fail-closed outages,
/// and 429/log secret redaction (SCRIPE-985, SCRIPE-986, SCRIPE-987).
/// </summary>
public sealed class ApiKeyBudgetAndDistributedCounterTests
{
    [Theory]
    [InlineData(2026, 12, 14, 15, 2026, 11, 15, 2026, 12, 15)]
    [InlineData(2026, 12, 15, 15, 2026, 12, 15, 2027, 1, 15)]
    [InlineData(2026, 12, 31, 1, 2026, 12, 1, 2027, 1, 1)]
    [InlineData(2026, 12, 31, 99, 2026, 12, 28, 2027, 1, 28)]
    [InlineData(2026, 12, 1, 0, 2026, 12, 1, 2027, 1, 1)]
    public void QuotaWindowResolvesRollingUtcBoundariesAndClampsResetDay(
        int year,
        int month,
        int day,
        int resetDay,
        int expectedStartYear,
        int expectedStartMonth,
        int expectedStartDay,
        int expectedEndYear,
        int expectedEndMonth,
        int expectedEndDay
    )
    {
        var now = new DateTime(year, month, day, 12, 30, 0, DateTimeKind.Utc);
        var window = ApiKeyQuotaWindow.Resolve(now, resetDay);

        Assert.Equal(
            new DateTime(expectedStartYear, expectedStartMonth, expectedStartDay, 0, 0, 0, DateTimeKind.Utc),
            window.CycleStartUtc
        );
        Assert.Equal(
            new DateTime(expectedEndYear, expectedEndMonth, expectedEndDay, 0, 0, 0, DateTimeKind.Utc),
            window.CycleEndUtc
        );
        Assert.InRange(window.ResetDay, 1, 28);
    }

    [Fact]
    public async Task TwoInstancesSharingCounterStoreEnforceExactCombinedCeiling()
    {
        var sharedStore = new InMemoryApiKeyCounterStore();
        const int limit = 5;
        const int totalRequests = 16;

        var tasks = Enumerable
            .Range(0, totalRequests)
            .Select(i =>
                Task.Run(async () =>
                {
                    var hits = await sharedStore.IncrementFixedWindowAsync(
                        $"ratelimit:apikey:shared-key:{(i % 2)}:minute",
                        TimeSpan.FromMinutes(2)
                    );
                    _ = hits;
                    return await sharedStore.IncrementFixedWindowAsync(
                        "ratelimit:apikey:same-key:202612311000",
                        TimeSpan.FromMinutes(2)
                    );
                })
            );

        var results = await Task.WhenAll(tasks);
        Assert.Equal(limit, results.Count(v => v <= limit));
        Assert.Equal(totalRequests - limit, results.Count(v => v > limit));
    }

    [Fact]
    public async Task ColdCacheLoadForOneKeyDoesNotBlockUnrelatedTenantKey()
    {
        var store = new InMemoryApiKeyCounterStore();
        var tenantALoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseTenantA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tenantATask = store.IncrementMonthlyQuotaAsync(
            "quota:apikey:tenant-a:cycle:20261201",
            TimeSpan.FromDays(35),
            async _ =>
            {
                tenantALoadStarted.SetResult();
                await releaseTenantA.Task;
                return 0;
            }
        );

        await tenantALoadStarted.Task;

        // Tenant B must complete immediately even while Tenant A is blocked inside baselineFactory.
        var tenantBHits = await store.IncrementMonthlyQuotaAsync(
            "quota:apikey:tenant-b:cycle:20261201",
            TimeSpan.FromDays(35),
            _ => Task.FromResult(3L)
        );
        Assert.Equal(4L, tenantBHits);

        releaseTenantA.SetResult();
        Assert.Equal(1L, await tenantATask);
    }

    [Fact]
    public async Task MinuteRejectionDoesNotConsumeMonthlyQuotaAndRedactsSecret()
    {
        var now = new DateTime(2026, 12, 15, 10, 0, 10, DateTimeKind.Utc);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(now));
        var store = new InMemoryApiKeyCounterStore(clock);

        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        const string rawSecret = "sc_live_canarySecretValueForRedactionTest";
        var keyHash = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawSecret)
            )
        );

        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIntegrationsModule(new ConfigurationBuilder().Build());
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        ));
        services.AddSingleton(clock);
        services.AddSingleton<IApiKeyCounterStore>(store);
        services.AddSingleton(Substitute.For<ICreatorSecurityAuthorityResolver>());
        services.AddSingleton(Substitute.For<ICacheService>());
        services.AddSingleton(Substitute.For<IUserPermissionCache>());
        services.AddSingleton<IDistributedLock, InMemoryDistributedLock>();
        await using var provider = services.BuildServiceProvider();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            db.ApiKeys.Add(
                new ApiKey
                {
                    Id = keyId,
                    TenantId = tenantId,
                    Name = "BudgetKey",
                    Prefix = "canarySe",
                    KeyHash = keyHash,
                    Scopes = "apikeys.view",
                    RateLimitPerMinute = 0,
                    MonthlyQuota = 2,
                    QuotaResetDay = 15,
                    CreatedBy = Guid.NewGuid(),
                }
            );
            // Prior-cycle log (day 14) and a 429 log on day 15 must both be excluded from active cycle.
            db.ApiKeyUsageLogs.AddRange(
                new ApiKeyUsageLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = keyId,
                    TenantId = tenantId,
                    RequestedAt = new DateTime(2026, 12, 14, 23, 59, 0, DateTimeKind.Utc),
                    StatusCode = 200,
                    Endpoint = "/prior",
                    Method = "GET",
                },
                new ApiKeyUsageLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = keyId,
                    TenantId = tenantId,
                    RequestedAt = now.AddMinutes(-1),
                    StatusCode = 429,
                    Endpoint = "/blocked",
                    Method = "GET",
                }
            );
            await db.SaveChangesAsync();
        }

        await using var reqScope = provider.CreateAsyncScope();
        var ctx = new DefaultHttpContext
        {
            RequestServices = reqScope.ServiceProvider,
        };
        ctx.Request.Headers["X-API-Key"] = rawSecret;
        ctx.Request.Path = "/api/v1/resource";
        ctx.Request.QueryString = new QueryString("?token=superSecretQueryParam");
        ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
        var bodyStream = new MemoryStream();
        ctx.Response.Body = bodyStream;

        var middleware = new ApiKeyUsageMiddleware(_ => throw new InvalidOperationException(), provider);
        await middleware.InvokeAsync(ctx);

        Assert.Equal(StatusCodes.Status429TooManyRequests, ctx.Response.StatusCode);
        Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
        Assert.Equal("50", ctx.Response.Headers.RetryAfter.ToString());
        Assert.True(ctx.Response.Headers.ContainsKey("X-RateLimit-Limit"));
        Assert.False(ctx.Response.Headers.ContainsKey("X-Quota-Limit"));

        bodyStream.Position = 0;
        var body = await new StreamReader(bodyStream).ReadToEndAsync();
        Assert.DoesNotContain(rawSecret, body, StringComparison.Ordinal);
        Assert.DoesNotContain("superSecretQueryParam", body, StringComparison.Ordinal);

        // Monthly counter must remain untouched (0 prior active non-429 hits + 1 == 1).
        var window = ApiKeyQuotaWindow.Resolve(now, 15);
        var firstMonthlyHit = await store.IncrementMonthlyQuotaAsync(
            window.CacheKey(keyId),
            TimeSpan.FromDays(35),
            _ => Task.FromResult(0L)
        );
        Assert.Equal(1L, firstMonthlyHit);
    }

    [Fact]
    public async Task CounterStoreOutageFailsClosedWith503AndRetryAfter()
    {
        var failingStore = Substitute.For<IApiKeyCounterStore>();
        failingStore
            .IncrementFixedWindowAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromException<long>(
                    new ApiKeyCounterUnavailableException("Store unavailable")
                )
            );

        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        const string rawSecret = "sc_live_outageTestKeySecret";
        var keyHash = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawSecret)
            )
        );
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        ));
        services.AddSingleton(failingStore);
        services.AddSingleton(Substitute.For<ICreatorSecurityAuthorityResolver>());
        services.AddSingleton(Substitute.For<ICacheService>());
        services.AddSingleton(Substitute.For<IUserPermissionCache>());
        await using var provider = services.BuildServiceProvider();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            db.ApiKeys.Add(
                new ApiKey
                {
                    Id = keyId,
                    TenantId = tenantId,
                    Name = "OutageKey",
                    Prefix = "outageKe",
                    KeyHash = keyHash,
                    Scopes = "apikeys.view",
                    RateLimitPerMinute = 100,
                    CreatedBy = Guid.NewGuid(),
                }
            );
            await db.SaveChangesAsync();
        }

        await using var reqScope = provider.CreateAsyncScope();
        var ctx = new DefaultHttpContext { RequestServices = reqScope.ServiceProvider };
        ctx.Request.Headers["X-API-Key"] = rawSecret;
        ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
        var nextCalled = false;

        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            provider
        );
        await middleware.InvokeAsync(ctx);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, ctx.Response.StatusCode);
        Assert.Equal("30", ctx.Response.Headers.RetryAfter.ToString());
        Assert.Equal("no-store", ctx.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task QuotaAlertAndStatsAggregatorJobsSurviveCorruptCacheCounters()
    {
        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        await using var db = new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                Name = "AlertKey",
                Prefix = "alertPre",
                KeyHash = "hash",
                Scopes = "apikeys.view",
                MonthlyQuota = 10,
                QuotaResetDay = 15,
                AlertThresholdPercent = 50,
                TotalHits = 5,
            }
        );
        await db.SaveChangesAsync();

        var cache = Substitute.For<ICacheService>();
        var counterStore = Substitute.For<IApiKeyCounterStore>();
        counterStore.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((long?)null);

        var alertJob = new ApiKeyQuotaAlertJob(
            db,
            cache,
            counterStore,
            NullLogger<ApiKeyQuotaAlertJob>.Instance
        );
        await alertJob.ExecuteAsync();

        var aggJob = new ApiKeyStatsAggregatorJob(
            db,
            counterStore,
            NullLogger<ApiKeyStatsAggregatorJob>.Instance
        );
        await aggJob.ExecuteAsync();
    }

    [Fact]
    public async Task QuotaResetJobEvictsOnlyPreviousCycleCacheKey()
    {
        var now = new DateTime(2026, 12, 15, 0, 0, 5, DateTimeKind.Utc);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(now));

        var tenantId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        await using var db = new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );
        db.ApiKeys.Add(
            new ApiKey
            {
                Id = keyId,
                TenantId = tenantId,
                Name = "ResetKey",
                Prefix = "resetPre",
                KeyHash = "hash",
                Scopes = "apikeys.view",
                MonthlyQuota = 100,
                QuotaResetDay = 15,
            }
        );
        await db.SaveChangesAsync();

        var counterStore = Substitute.For<IApiKeyCounterStore>();
        var job = new ApiKeyQuotaResetJob(
            db,
            counterStore,
            NullLogger<ApiKeyQuotaResetJob>.Instance,
            clock: clock
        );
        await job.ExecuteAsync();

        var window = ApiKeyQuotaWindow.Resolve(now, 15);
        await counterStore.Received(1).RemoveAsync(window.PreviousCycleCacheKey(keyId), Arg.Any<CancellationToken>());
        await counterStore.DidNotReceive().RemoveAsync(window.CacheKey(keyId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RedisApiKeyCounterStoreQualifiesKeysGuardsOverflowAndHandlesCorruptValues()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);

        string? capturedScript = null;
        RedisKey[]? capturedKeys = null;
        RedisValue[]? capturedValues = null;
        db.ScriptEvaluateAsync(
                Arg.Do<string>(s => capturedScript = s),
                Arg.Do<RedisKey[]>(k => capturedKeys = k),
                Arg.Do<RedisValue[]>(v => capturedValues = v),
                Arg.Any<CommandFlags>()
            )
            .Returns(RedisResult.Create(5L));

        var store = new RedisApiKeyCounterStore(
            redis,
            NullLogger<RedisApiKeyCounterStore>.Instance,
            failClosedOnError: true,
            keyPrefix: "scripe:"
        );

        var hits = await store.IncrementFixedWindowAsync("ratelimit:apikey:k1:m1", TimeSpan.FromMinutes(2));
        Assert.Equal(5L, hits);
        Assert.NotNull(capturedScript);
        Assert.Contains("raw == ARGV[2]", capturedScript, StringComparison.Ordinal);
        Assert.Contains("return ARGV[2]", capturedScript, StringComparison.Ordinal);
        Assert.NotNull(capturedKeys);
        Assert.Equal("scripe:ratelimit:apikey:k1:m1", (string)capturedKeys![0]!);
        Assert.NotNull(capturedValues);
        Assert.Equal("9223372036854775807", (string)capturedValues![1]!);

        // Verify bulk-string max-int64 return converts without IEEE-754 double wraparound.
        db.ScriptEvaluateAsync(
                Arg.Any<string>(),
                Arg.Any<RedisKey[]>(),
                Arg.Any<RedisValue[]>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(RedisResult.Create((RedisValue)"9223372036854775807"));
        Assert.Equal(
            long.MaxValue,
            await store.IncrementFixedWindowAsync("ratelimit:apikey:k1:m1", TimeSpan.FromMinutes(2))
        );

        // Raw unquoted integer reads succeed; corrupt/negative values return null (never throw).
        db.StringGetAsync("scripe:hits:apikey:k1:total", Arg.Any<CommandFlags>()).Returns((RedisValue)"42");
        db.StringGetAsync("scripe:hits:apikey:k1:corrupt", Arg.Any<CommandFlags>()).Returns((RedisValue)"not-a-number");
        db.StringGetAsync("scripe:hits:apikey:k1:negative", Arg.Any<CommandFlags>()).Returns((RedisValue)"-5");

        Assert.Equal(42L, await store.GetAsync("hits:apikey:k1:total"));
        Assert.Null(await store.GetAsync("hits:apikey:k1:corrupt"));
        Assert.Null(await store.GetAsync("hits:apikey:k1:negative"));

        await store.RemoveAsync("quota:apikey:k1:cycle:20261101");
        await db.Received(1)
            .KeyDeleteAsync((RedisKey)"scripe:quota:apikey:k1:cycle:20261101", Arg.Any<CommandFlags>());

        // Fail-closed throws ApiKeyCounterUnavailableException; fail-open returns 1L.
        db.ScriptEvaluateAsync(
                Arg.Any<string>(),
                Arg.Any<RedisKey[]>(),
                Arg.Any<RedisValue[]>(),
                Arg.Any<CommandFlags>()
            )
            .Returns<RedisResult>(_ => throw new RedisConnectionException(ConnectionFailureType.SocketFailure, "down"));

        await Assert.ThrowsAsync<ApiKeyCounterUnavailableException>(() =>
            store.IncrementFixedWindowAsync("ratelimit:apikey:k1:m1", TimeSpan.FromMinutes(2))
        );

        var openStore = new RedisApiKeyCounterStore(
            redis,
            NullLogger<RedisApiKeyCounterStore>.Instance,
            failClosedOnError: false,
            keyPrefix: "scripe:"
        );
        Assert.Equal(
            1L,
            await openStore.IncrementFixedWindowAsync("ratelimit:apikey:k1:m1", TimeSpan.FromMinutes(2))
        );
    }

    [Fact]
    public async Task RedisCacheServiceGetLongAsyncReturnsNullOnCorruptOrNegativeValues()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        db.StringGetAsync("app:valid", Arg.Any<CommandFlags>()).Returns((RedisValue)"42");
        db.StringGetAsync("app:corrupt", Arg.Any<CommandFlags>()).Returns((RedisValue)"corrupt-value");
        db.StringGetAsync("app:negative", Arg.Any<CommandFlags>()).Returns((RedisValue)"-1");

        var service = new RedisCacheService(
            Substitute.For<IDistributedCache>(),
            redis,
            NullLogger<RedisCacheService>.Instance
        );

        Assert.Equal(42L, await service.GetLongAsync("valid"));
        Assert.Null(await service.GetLongAsync("corrupt"));
        Assert.Null(await service.GetLongAsync("negative"));
    }

    [Fact]
    public async Task ProductionWithoutRedisRegistersFailClosedApiKeyCounterStore()
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "false",
                    ["RateLimiting:FailClosedWhenStoreUnavailable"] = "true",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(env);
        services.AddRateLimitingConfiguration(config);
        await using var provider = services.BuildServiceProvider();

        var store = provider.GetRequiredService<IApiKeyCounterStore>();
        Assert.IsType<FailClosedApiKeyCounterStore>(store);
        await Assert.ThrowsAsync<ApiKeyCounterUnavailableException>(() =>
            store.IncrementFixedWindowAsync("k", TimeSpan.FromMinutes(1))
        );
    }

    [Fact]
    public async Task InMemoryMiddlewareToStatsAndJobsRoundtripUsesSingleCounterStore()
    {
        var now = new DateTime(2026, 12, 28, 10, 0, 5, DateTimeKind.Utc);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(now));
        var counterStore = new InMemoryApiKeyCounterStore(clock);

        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        const string rawSecret = "sc_live_singleStoreRoundtripKey";
        var keyHash = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawSecret)
            )
        );

        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(creatorId);
        currentUser.TenantId.Returns(tenantId);

        var authority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        authority
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["MEMBER"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    []
                )
            );
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(keyId.ToString()).Returns(keyId);
        var cache = Substitute.For<ICacheService>();
        cache.GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        ));
        services.AddSingleton(clock);
        services.AddSingleton<IApiKeyCounterStore>(counterStore);
        services.AddSingleton(authority);
        await using var provider = services.BuildServiceProvider();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            db.ApiKeys.Add(
                new ApiKey
                {
                    Id = keyId,
                    TenantId = tenantId,
                    Name = "RoundtripKey",
                    Prefix = "roundtri",
                    KeyHash = keyHash,
                    Scopes = "apikeys.view",
                    RateLimitPerMinute = 10,
                    MonthlyQuota = 1,
                    QuotaResetDay = 31, // clamped to 28
                    AlertThresholdPercent = 50,
                    CreatedBy = creatorId,
                }
            );
            await db.SaveChangesAsync();
        }

        // Send 1 allowed request (200) using InMemoryApiKeyCounterStore.
        await using (var reqScope = provider.CreateAsyncScope())
        {
            var ctx = new DefaultHttpContext { RequestServices = reqScope.ServiceProvider };
            ctx.Request.Headers["X-API-Key"] = rawSecret;
            ctx.Request.Path = "/api/v1/resource";
            ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
            var middleware = new ApiKeyUsageMiddleware(
                c =>
                {
                    c.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                provider
            );
            await middleware.InvokeAsync(ctx);
            Assert.Equal(StatusCodes.Status200OK, ctx.Response.StatusCode);
        }

        // Wait deterministically for the background telemetry writer to update the shared store.
        long? observedTotal = null;
        for (var i = 0; i < 200; i++)
        {
            observedTotal = await counterStore.GetAsync($"hits:apikey:{keyId}:total");
            if (observedTotal is >= 1)
                break;
            await Task.Delay(25);
        }
        Assert.Equal(1L, observedTotal);

        await using var checkScope = provider.CreateAsyncScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var readRepo = new ApiKeyReadRepository(checkDb);
        var statsHandler = new GetApiKeyStatsQueryHandler(readRepo, counterStore, idEncryption, clock);
        var statsResult = await statsHandler.Handle(
            new GetApiKeyStatsQuery(keyId.ToString(), tenantId),
            CancellationToken.None
        );
        Assert.True(statsResult.IsSuccess);
        Assert.Equal(1L, statsResult.Value.TotalHits);
        Assert.Equal(1L, statsResult.Value.CurrentMonthHits);
        Assert.Equal(1L, statsResult.Value.CurrentMinuteHits);

        // QuotaAlertJob sees currentHits == 1 (100% >= 50%) and stamps daily dedup key.
        var alertJob = new ApiKeyQuotaAlertJob(
            checkDb,
            cache,
            counterStore,
            NullLogger<ApiKeyQuotaAlertJob>.Instance,
            clock: clock
        );
        await alertJob.ExecuteAsync();
        await cache.Received(1)
            .SetAsync(
                $"quota:alert:sent:{keyId}:{now:yyyyMMdd}",
                "true",
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );

        // QuotaResetJob running on day 28 must evict the previous cycle key for clamped QuotaResetDay=31.
        var window = ApiKeyQuotaWindow.Resolve(now, 31);
        var prevKey = window.PreviousCycleCacheKey(keyId);
        await counterStore.IncrementMetricCounterAsync(prevKey, baseline: 4L);
        Assert.Equal(5L, await counterStore.GetAsync(prevKey));

        var resetJob = new ApiKeyQuotaResetJob(
            checkDb,
            counterStore,
            NullLogger<ApiKeyQuotaResetJob>.Instance,
            clock: clock
        );
        await resetJob.ExecuteAsync();
        Assert.Null(await counterStore.GetAsync(prevKey));
        Assert.Equal(1L, await counterStore.GetAsync(window.CacheKey(keyId)));
    }
}
