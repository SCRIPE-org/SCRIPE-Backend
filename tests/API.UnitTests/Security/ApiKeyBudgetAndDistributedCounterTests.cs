using System.Globalization;
using System.Net;
using API.Middleware;
using API.Security;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;
using Integrations.Infrastructure;
using Integrations.Infrastructure.BackgroundJobs;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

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
        cache.GetLongAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((long?)null);
        cache
            .GetAsync<string>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("corrupt-non-numeric");

        var alertJob = new ApiKeyQuotaAlertJob(
            db,
            cache,
            NullLogger<ApiKeyQuotaAlertJob>.Instance
        );
        await alertJob.ExecuteAsync();

        var aggJob = new ApiKeyStatsAggregatorJob(
            db,
            cache,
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

        var cache = Substitute.For<ICacheService>();
        var job = new ApiKeyQuotaResetJob(
            db,
            cache,
            NullLogger<ApiKeyQuotaResetJob>.Instance,
            clock: clock
        );
        await job.ExecuteAsync();

        var window = ApiKeyQuotaWindow.Resolve(now, 15);
        await cache.Received(1).RemoveAsync(window.PreviousCycleCacheKey(keyId), Arg.Any<CancellationToken>());
        await cache.DidNotReceive().RemoveAsync(window.CacheKey(keyId), Arg.Any<CancellationToken>());
    }
}
