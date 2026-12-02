using System.Net;
using Analytics.Application.Abstractions;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Persistence;
using Analytics.Infrastructure.Persistence.Repositories;
using Analytics.Infrastructure.Recording;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Analytics.Application.Tests.Integration;

[CollectionDefinition("Analytics PostgreSQL acceptance", DisableParallelization = true)]
public sealed class AnalyticsPostgreSqlAcceptanceCollection;

[Collection("Analytics PostgreSQL acceptance")]
public sealed class AnalyticsPostgreSqlAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_ANALYTICS_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";

    [AnalyticsPostgreSqlScratchFact]
    public async Task RecordAsync_ConcurrentIdempotencyKeyRaceReturnsOneDurableEventAndProjection()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var key = $"analytics-race-{Guid.NewGuid():N}";
        var eventName = $"test.idempotency.{Guid.NewGuid():N}";
        var barrier = new BothSavesBarrier();

        await using (var migrationContext = CreateContext(connectionString, tenantId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            var first = RecordAsync(connectionString, tenantId, barrier, Event(eventName, key));
            var second = RecordAsync(connectionString, tenantId, barrier, Event(eventName, key));
            var results = await Task.WhenAll(first, second);

            results.Should().OnlyContain(result => result.IsSuccess);
            results.Select(result => result.Value).Distinct().Should().ContainSingle();

            await using var verification = CreateContext(connectionString, tenantId);
            (
                await verification.AnalyticsEvents.CountAsync(item =>
                    item.TenantId == tenantId && item.IdempotencyKey == key
                )
            )
                .Should()
                .Be(1);
            var projection = await verification.AnalyticsDailyMetrics.SingleAsync(item =>
                item.TenantId == tenantId && item.EventName == eventName
            );
            projection.Count.Should().Be(1);
        }
        finally
        {
            await DeleteFixtureAsync(connectionString, tenantId, eventName);
        }
    }

    [AnalyticsPostgreSqlScratchFact]
    public async Task RecordAsync_ConcurrentDailyBucketRaceDropsOnlyLosingEventAtomically()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var eventName = $"test.daily-bucket.{Guid.NewGuid():N}";
        var barrier = new BothSavesBarrier();

        await using (var migrationContext = CreateContext(connectionString, tenantId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            var first = RecordAsync(connectionString, tenantId, barrier, Event(eventName, null));
            var second = RecordAsync(connectionString, tenantId, barrier, Event(eventName, null));
            var results = await Task.WhenAll(first, second);

            results.Count(result => result.IsSuccess && result.Value != Guid.Empty).Should().Be(1);
            results.Count(result => result.IsSuccess && result.Value == Guid.Empty).Should().Be(1);

            await using var verification = CreateContext(connectionString, tenantId);
            (
                await verification.AnalyticsEvents.CountAsync(item =>
                    item.TenantId == tenantId && item.EventName == eventName
                )
            )
                .Should()
                .Be(1);
            var projection = await verification.AnalyticsDailyMetrics.SingleAsync(item =>
                item.TenantId == tenantId && item.EventName == eventName
            );
            projection.Count.Should().Be(1);
        }
        finally
        {
            await DeleteFixtureAsync(connectionString, tenantId, eventName);
        }
    }

    private static async Task<Core.Application.Common.Result<Guid>> RecordAsync(
        string connectionString,
        Guid tenantId,
        BothSavesBarrier barrier,
        RecordAnalyticsEvent evt
    )
    {
        var user = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        await using var context = CreateContext(connectionString, tenantId, barrier, user);
        var events = new AnalyticsEventRepository(context);
        var metrics = new AnalyticsDailyMetricRepository(context);
        var recorder = new AnalyticsRecorder(
            events,
            metrics,
            new AnalyticsUnitOfWork(context),
            Substitute.For<IEntityTypeRegistry>(),
            user,
            Substitute.For<ILocalizer>(),
            NullLogger<AnalyticsRecorder>.Instance
        );

        return await recorder.RecordAsync(evt);
    }

    private static RecordAnalyticsEvent Event(string eventName, string? idempotencyKey) =>
        new()
        {
            EventName = eventName,
            SourceModule = "AnalyticsAcceptance",
            OccurredAt = DateTime.UtcNow,
            IdempotencyKey = idempotencyKey,
        };

    private static PostgreSqlAnalyticsDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        BothSavesBarrier? barrier = null,
        ICurrentUser? currentUser = null
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAnalyticsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlAnalyticsDbContext).Assembly.GetName().Name
                    )
            )
            .AddInterceptors(barrier is null ? [] : [barrier])
            .Options;
        return new PostgreSqlAnalyticsDbContext(
            options,
            new DatabaseOptions { Provider = nameof(DatabaseProvider.PostgreSql), Mode = "Multi" },
            currentUser ?? FakeCurrentUser.Authenticated().ForTenant(tenantId)
        );
    }

    private static async Task DeleteFixtureAsync(
        string connectionString,
        Guid tenantId,
        string eventName
    )
    {
        await using var cleanup = CreateContext(connectionString, tenantId);
        await cleanup
            .AnalyticsEvents.Where(item => item.TenantId == tenantId && item.EventName == eventName)
            .ExecuteDeleteAsync();
        await cleanup
            .AnalyticsDailyMetrics.Where(item =>
                item.TenantId == tenantId && item.EventName == eventName
            )
            .ExecuteDeleteAsync();
    }

    private static string RequireApprovedConnection()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved PostgreSQL scratch database."
            );

        var builder = new NpgsqlConnectionStringBuilder(value);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
            throw new InvalidOperationException(
                "Analytics acceptance requires the exact approved loopback scratch database."
            );

        return value;
    }

    private sealed class BothSavesBarrier : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _arrivals = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _count;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _count) == 2)
                _arrivals.TrySetResult();

            await _arrivals.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            return result;
        }
    }
}

public sealed class AnalyticsPostgreSqlScratchFactAttribute : FactAttribute
{
    public AnalyticsPostgreSqlScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_ANALYTICS_POSTGRESQL_TEST")
            )
        )
            Skip =
                "Set SCRIPE_ANALYTICS_POSTGRESQL_TEST to the approved loopback Analytics scratch database.";
    }
}
