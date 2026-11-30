using System.Data.Common;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using TestCommon.Authorization;

namespace Academy.Application.Tests.Sessions;

public sealed class TrainingSessionPostgreSqlTests
{
    private const string ConnectionVariable = "SCRIPE_ACADEMY_S5_POSTGRES_TEST_CONNECTION";

    [IsolatedPostgreSqlFact]
    public async Task Simultaneous_schedules_for_the_same_coach_can_only_save_one()
    {
        var tenant = Guid.NewGuid();
        var coach = new SessionCoachDto(Guid.NewGuid(), "Synthetic Coach", false);
        var gate = new SynchronizeOverlapReads();
        await using var firstContext = Open(tenant, gate);
        await using var secondContext = Open(tenant, gate);
        var first = NewSession(tenant);
        var second = NewSession(tenant);

        var outcomes = await Task.WhenAll(
            new TrainingSessionStore(firstContext).SaveScheduleAsync(first, true, [coach], default),
            new TrainingSessionStore(secondContext).SaveScheduleAsync(
                second,
                true,
                [coach],
                default
            )
        );

        Assert.Single(outcomes.Where(success => success));
        await using var persisted = Open(tenant);
        Assert.Single(await persisted.TrainingSessions.AsNoTracking().ToListAsync());
        Assert.Single(await persisted.SessionCoaches.AsNoTracking().ToListAsync());
        Assert.Equal(
            1L,
            (await persisted.Set<TrainingSessionSchedulingFence>().SingleAsync()).Revision
        );
    }

    [IsolatedPostgreSqlFact]
    public async Task A_stale_transition_does_not_overwrite_a_committed_change()
    {
        var tenant = Guid.NewGuid();
        await using var firstContext = Open(tenant);
        await using var secondContext = Open(tenant);
        var firstStore = new TrainingSessionStore(firstContext);
        var secondStore = new TrainingSessionStore(secondContext);
        var first = NewSession(tenant);
        var coach = new SessionCoachDto(Guid.NewGuid(), "Synthetic Coach", false);
        Assert.True(await firstStore.SaveScheduleAsync(first, true, [coach], default));
        var firstVersion = first.RowVersion!.ToArray();

        var second = Assert.IsType<TrainingSession>(
            await secondStore.FindAsync(tenant, first.Id, true, default)
        );
        Assert.True(first.TryTransition(TrainingSessionStatus.Cancelled, "Synthetic cancellation"));
        Assert.True(second.TryTransition(TrainingSessionStatus.InProgress, null));
        Assert.True(await firstStore.SaveTransitionAsync(first, default));
        Assert.False(await secondStore.SaveTransitionAsync(second, default));

        await using var persisted = Open(tenant);
        var saved = await persisted.TrainingSessions.SingleAsync();
        Assert.Equal(TrainingSessionStatus.Cancelled, saved.Status);
        Assert.Equal("Synthetic cancellation", saved.CancellationReason);
        Assert.False(firstVersion.SequenceEqual(saved.RowVersion!));
        Assert.Equal(first.ModifiedBy, saved.ModifiedBy);
        Assert.NotNull(saved.ModifiedAt);
    }

    private static PostgreSqlAcademyDbContext Open(Guid tenant, params IInterceptor[] interceptors)
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(ConnectionVariable)
        );
        var host = connection.Host;
        var isLoopback =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (
                System.Net.IPAddress.TryParse(host, out var address)
                && System.Net.IPAddress.IsLoopback(address)
            );
        Assert.True(isLoopback, "Academy PostgreSQL tests require a loopback database host.");
        Assert.False(
            string.IsNullOrWhiteSpace(connection.Database)
                || string.Equals(
                    connection.Database,
                    "SCRIPE_UAT",
                    StringComparison.OrdinalIgnoreCase
                ),
            "Academy PostgreSQL tests must target an isolated disposable scratch database, never SCRIPE_UAT."
        );
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseNpgsql(connection.ConnectionString)
            .AddInterceptors(interceptors)
            .Options;
        return new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    private static TrainingSession NewSession(Guid tenant)
    {
        var start = new DateTime(2026, 11, 10, 17, 0, 0, DateTimeKind.Utc);
        return new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = tenant,
            GroupId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            BranchId = Guid.NewGuid(),
            GroupNameEn = "Synthetic Group",
            GroupNameAr = "مجموعة اختبار",
            OfferingNameEn = "Synthetic Offering",
            OfferingNameAr = "برنامج اختبار",
            StartUtc = start,
            EndUtc = start.AddHours(1),
            TimeZoneId = "Africa/Cairo",
            OccurrenceDate = DateOnly.FromDateTime(start),
            LocationMode = TrainingSessionLocationMode.ExternalLocation,
            ExternalLocationId = Guid.NewGuid(),
        };
    }

    public sealed class IsolatedPostgreSqlFactAttribute : FactAttribute
    {
        public IsolatedPostgreSqlFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip =
                    $"Set {ConnectionVariable} to the migrated isolated Codex PostgreSQL fixture.";
        }
    }

    private sealed class SynchronizeOverlapReads : DbCommandInterceptor
    {
        private int _readCount;
        private readonly TaskCompletionSource _bothRead = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default
        )
        {
            if (
                command.CommandText.Contains("SELECT EXISTS", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("TrainingSessions", StringComparison.Ordinal)
            )
            {
                if (Interlocked.Increment(ref _readCount) == 2)
                    _bothRead.SetResult();
                await _bothRead.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
}
