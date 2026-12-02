using System.Net;
using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Entitlements.Application.Tests.Integration;

public sealed class EntitlementsWebhookPostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_ENTITLEMENTS_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";

    [PostgreSqlScratchFact]
    public async Task PaymobRetryClaim_ConcurrentDeliveriesHaveOneDatabaseWinner()
    {
        var connectionString = RequireApprovedConnection();
        var eventId = $"paymob:{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;
        var safeMetadata = "{\"eventType\":\"safe\"}";

        await using (var migrationContext = CreateContext(connectionString))
        {
            await migrationContext.Database.MigrateAsync();
            migrationContext.PaymobEventLogs.Add(
                new PaymobEventLog
                {
                    Id = Guid.NewGuid(),
                    PaymobEventId = eventId,
                    EventType = "paymob.transaction.success",
                    Status = "Failed",
                    AttemptCount = 1,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await migrationContext.SaveChangesAsync();
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> ClaimAsync(DateTime claimedAt)
        {
            await using var context = CreateContext(connectionString);
            await start.Task;
            return await new PaymobEventLogRepository(context).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                safeMetadata,
                claimedAt
            );
        }

        try
        {
            var first = ClaimAsync(now);
            var second = ClaimAsync(now.AddSeconds(1));
            start.TrySetResult();
            var winners = (await Task.WhenAll(first, second)).Count(claimed => claimed);

            winners.Should().Be(1);

            await using var verify = CreateContext(connectionString);
            var persisted = await verify
                .PaymobEventLogs.AsNoTracking()
                .SingleAsync(e => e.PaymobEventId == eventId);
            persisted.Status.Should().Be("Processing");
            persisted.AttemptCount.Should().Be(2);
            persisted.SafeMetadataJson.Should().Be(safeMetadata);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString);
            await cleanup
                .PaymobEventLogs.IgnoreQueryFilters()
                .Where(e => e.PaymobEventId == eventId)
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task StripeRetryClaim_ConcurrentDeliveriesHaveOneDatabaseWinner()
    {
        var connectionString = RequireApprovedConnection();
        var eventId = $"evt_{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;
        var firstMetadata = "{\"eventType\":\"checkout.session.completed\",\"winner\":\"first\"}";
        var secondMetadata = "{\"eventType\":\"checkout.session.completed\",\"winner\":\"second\"}";

        await using (var migrationContext = CreateContext(connectionString))
        {
            await migrationContext.Database.MigrateAsync();
            migrationContext.StripeEventLogs.Add(
                new StripeEventLog
                {
                    Id = Guid.NewGuid(),
                    StripeEventId = eventId,
                    EventType = "checkout.session.completed",
                    Status = "Failed",
                    AttemptCount = 1,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await migrationContext.SaveChangesAsync();
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> ClaimAsync(string safeMetadata, DateTime claimedAt)
        {
            await using var context = CreateContext(connectionString);
            await start.Task;
            return await new StripeEventLogRepository(context).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                safeMetadata,
                claimedAt
            );
        }

        try
        {
            var first = ClaimAsync(firstMetadata, now);
            var second = ClaimAsync(secondMetadata, now.AddSeconds(1));
            start.TrySetResult();
            var winners = (await Task.WhenAll(first, second)).Count(claimed => claimed);

            winners.Should().Be(1);

            await using var verify = CreateContext(connectionString);
            var persisted = await verify
                .StripeEventLogs.AsNoTracking()
                .SingleAsync(e => e.StripeEventId == eventId);
            persisted.Status.Should().Be("Processing");
            persisted.AttemptCount.Should().Be(2);
            persisted.SafeMetadataJson.Should().BeOneOf(firstMetadata, secondMetadata);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString);
            await cleanup
                .StripeEventLogs.IgnoreQueryFilters()
                .Where(e => e.StripeEventId == eventId)
                .ExecuteDeleteAsync();
        }
    }

    private static PostgreSqlEntitlementsDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql =>
                    npgsql.MigrationsAssembly(
                        typeof(PostgreSqlEntitlementsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString }
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable PostgreSQL scratch database."
            );
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                $"Entitlements PostgreSQL acceptance requires the approved loopback {ApprovedDatabase} database."
            );
        }

        return connectionString;
    }
}

public sealed class PostgreSqlScratchFactAttribute : FactAttribute
{
    public PostgreSqlScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    EntitlementsWebhookPostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip = "Requires the explicitly configured disposable PostgreSQL scratch database.";
        }
    }
}

public sealed class EntitlementsWebhookSqlServerAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_ENTITLEMENTS_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ENTITLEMENTS_SQLSERVER_TEST";

    [SqlServerScratchFact]
    public async Task PaymobRetryClaim_ConcurrentDeliveriesHaveOneDatabaseWinner()
    {
        var connectionString = RequireApprovedConnection();
        var eventId = $"paymob-sqlserver:{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;
        var safeMetadata = "{\"eventType\":\"safe\"}";

        await using (var migrationContext = CreateContext(connectionString))
        {
            await migrationContext.Database.MigrateAsync();
            migrationContext.PaymobEventLogs.Add(
                new PaymobEventLog
                {
                    Id = Guid.NewGuid(),
                    PaymobEventId = eventId,
                    EventType = "paymob.transaction.success",
                    Status = "Failed",
                    AttemptCount = 1,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await migrationContext.SaveChangesAsync();
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> ClaimAsync(DateTime claimedAt)
        {
            await using var context = CreateContext(connectionString);
            await start.Task;
            return await new PaymobEventLogRepository(context).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                safeMetadata,
                claimedAt
            );
        }

        try
        {
            var first = ClaimAsync(now);
            var second = ClaimAsync(now.AddSeconds(1));
            start.TrySetResult();
            var claims = await Task.WhenAll(first, second);
            claims.Count(claimed => claimed).Should().Be(1);

            await using var verify = CreateContext(connectionString);
            var persisted = await verify
                .PaymobEventLogs.AsNoTracking()
                .SingleAsync(e => e.PaymobEventId == eventId);
            persisted.Status.Should().Be("Processing");
            persisted.AttemptCount.Should().Be(2);
            persisted.SafeMetadataJson.Should().Be(safeMetadata);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString);
            await cleanup
                .PaymobEventLogs.IgnoreQueryFilters()
                .Where(e => e.PaymobEventId == eventId)
                .ExecuteDeleteAsync();
        }
    }

    [SqlServerScratchFact]
    public async Task StripeRetryClaim_ConcurrentDeliveriesHaveOneDatabaseWinner()
    {
        var connectionString = RequireApprovedConnection();
        var eventId = $"evt_{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;
        var firstMetadata = "{\"eventType\":\"checkout.session.completed\",\"winner\":\"first\"}";
        var secondMetadata = "{\"eventType\":\"checkout.session.completed\",\"winner\":\"second\"}";

        await using (var migrationContext = CreateContext(connectionString))
        {
            await migrationContext.Database.MigrateAsync();
            migrationContext.StripeEventLogs.Add(
                new StripeEventLog
                {
                    Id = Guid.NewGuid(),
                    StripeEventId = eventId,
                    EventType = "checkout.session.completed",
                    Status = "Failed",
                    AttemptCount = 1,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await migrationContext.SaveChangesAsync();
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> ClaimAsync(string safeMetadata, DateTime claimedAt)
        {
            await using var context = CreateContext(connectionString);
            await start.Task;
            return await new StripeEventLogRepository(context).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                safeMetadata,
                claimedAt
            );
        }

        try
        {
            var first = ClaimAsync(firstMetadata, now);
            var second = ClaimAsync(secondMetadata, now.AddSeconds(1));
            start.TrySetResult();
            (await Task.WhenAll(first, second)).Count(claimed => claimed).Should().Be(1);

            await using var verify = CreateContext(connectionString);
            var persisted = await verify
                .StripeEventLogs.AsNoTracking()
                .SingleAsync(e => e.StripeEventId == eventId);
            persisted.Status.Should().Be("Processing");
            persisted.AttemptCount.Should().Be(2);
            persisted.SafeMetadataJson.Should().BeOneOf(firstMetadata, secondMetadata);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString);
            await cleanup
                .StripeEventLogs.IgnoreQueryFilters()
                .Where(e => e.StripeEventId == eventId)
                .ExecuteDeleteAsync();
        }
    }

    private static SqlServerEntitlementsDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<SqlServerEntitlementsDbContext>()
            .UseSqlServer(
                connectionString,
                sqlServer =>
                    sqlServer.MigrationsAssembly(
                        typeof(SqlServerEntitlementsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        return new SqlServerEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer", ConnectionString = connectionString }
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable LocalDB database."
            );

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (
            !builder.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(builder.InitialCatalog, ApprovedDatabase, StringComparison.Ordinal)
            || !builder.IntegratedSecurity
        )
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} requires LocalDB, integrated security, and database {ApprovedDatabase}."
            );
        }

        return connectionString;
    }
}

public sealed class SqlServerScratchFactAttribute : FactAttribute
{
    public SqlServerScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    EntitlementsWebhookSqlServerAcceptanceTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                "Requires the explicitly configured disposable SQL Server LocalDB scratch database.";
        }
    }
}
