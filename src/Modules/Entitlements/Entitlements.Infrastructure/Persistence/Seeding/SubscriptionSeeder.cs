
using System.Data.Common;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds default subscriptions for tenants that don't have one.
/// Runs after EditionSeeder to ensure editions exist.
/// Distribution: 60% Standard, 25% Enterprise, 15% Free.
/// Idempotent — only creates subscriptions for tenants that have none.
///
/// Provider-agnostic: supports SQL Server, Oracle, and PostgreSQL.
/// In single-DB mode, queries Tenants from the same database (no cross-DB connection).
/// In multi-DB mode, opens a provider-agnostic connection to the Identity database.
/// </summary>
public static class SubscriptionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var entitlementsDb = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("SubscriptionSeeder");

        // 1. Check if subscriptions already exist — if yes, skip entirely
        var existingCount = await entitlementsDb
            .TenantSubscriptions.Where(s => !s.IsDeleted)
            .CountAsync();

        if (existingCount > 0)
        {
            logger.LogInformation(
                "SubscriptionSeeder: Subscriptions already exist ({Count}), skipping",
                existingCount
            );
            return;
        }

        // 2. Load editions
        var editions = await entitlementsDb
            .Editions.Where(e => !e.IsDeleted && !e.IsRetired)
            .ToListAsync();

        if (editions.Count == 0)
        {
            logger.LogWarning(
                "SubscriptionSeeder: No editions found, skipping subscription seeding"
            );
            return;
        }

        // 3. Get tenant IDs.
        //    In single-DB mode, the Tenants table is in the SAME database — use the existing context.
        //    In multi-DB mode, open a separate provider-agnostic connection to the Identity database.
        //    Since IHostedService instances may run concurrently (.NET 8+),
        //    the Identity module's migration may not have completed yet — retry with delay.
        var dbOptions = scope.ServiceProvider.GetRequiredService<DatabaseOptions>();
        var tenantIds = new List<Guid>();
        const int maxRetries = 5;
        const int retryDelayMs = 3000; // 3 seconds between retries

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                if (dbOptions.IsSingleDatabase)
                {
                    // Single-DB: Tenants table is in the SAME database as Entitlements.
                    // Use the entitlements context's own connection — no cross-DB needed.
                    tenantIds = await QueryTenantIdsViaContext(
                        entitlementsDb,
                        dbOptions.GetProvider()
                    );
                }
                else
                {
                    // Multi-DB: Tenants table is in the IDENTITY database.
                    // Open a provider-agnostic connection using the shared connection string.
                    var config =
                        scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
                    var identityConnectionString = config["Database:ConnectionString"];
                    if (string.IsNullOrEmpty(identityConnectionString))
                    {
                        logger.LogWarning(
                            "SubscriptionSeeder: No Identity connection string found, skipping"
                        );
                        return;
                    }

                    tenantIds = await QueryTenantIdsViaSeparateConnection(
                        identityConnectionString,
                        dbOptions.GetProvider()
                    );
                }

                // Success — break out of retry loop
                break;
            }
            catch (Exception) when (attempt < maxRetries)
            {
                logger.LogInformation(
                    "SubscriptionSeeder: Tenants table not ready (attempt {Attempt}/{Max}), "
                        + "waiting for Identity module migration... retrying in {Delay}s",
                    attempt,
                    maxRetries,
                    retryDelayMs / 1000
                );
                await Task.Delay(retryDelayMs);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "SubscriptionSeeder: Could not query Tenants table after {Max} attempts, skipping",
                    maxRetries
                );
                return;
            }
        }

        if (tenantIds.Count == 0)
        {
            logger.LogInformation("SubscriptionSeeder: No tenants found, skipping");
            return;
        }

        var editionByName = editions.ToDictionary(
            e => e.Name.ToLowerInvariant(),
            e => e,
            StringComparer.OrdinalIgnoreCase);
        var freeEdition = editionByName.GetValueOrDefault("free") ?? editions[0];
        var standardEdition =
            editionByName.GetValueOrDefault("standard")
            ?? editions[Math.Min(1, editions.Count - 1)];
        var enterpriseEdition = editionByName.GetValueOrDefault("enterprise") ?? editions[^1];

        // 4. Assign editions with realistic distribution
        var rng = new Random(42); // Deterministic seed for reproducible results
        var subscriptions = new List<TenantSubscription>();
        var now = DateTime.UtcNow;

        foreach (var tenantId in tenantIds)
        {
            var roll = rng.NextDouble();
            var edition = roll switch
            {
                < 0.15 => freeEdition, // 15% Free
                < 0.75 => standardEdition, // 60% Standard
                _ => enterpriseEdition, // 25% Enterprise
            };

            subscriptions.Add(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EditionId = edition.Id,
                    Type = edition.IsFree ? SubscriptionType.Free : SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    StartDate = now.AddDays(-rng.Next(30, 365)),
                    EndDate = null,
                    CreatedAt = now,
                }
            );
        }

        // 5. Bulk insert
        await entitlementsDb.TenantSubscriptions.AddRangeAsync(subscriptions);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        logger.LogInformation(
            "SubscriptionSeeder: Assigned subscriptions to {Count} tenants "
                + "(Free: {Free}, Standard: {Std}, Enterprise: {Ent})",
            subscriptions.Count,
            subscriptions.Count(s => s.EditionId == freeEdition.Id),
            subscriptions.Count(s => s.EditionId == standardEdition.Id),
            subscriptions.Count(s => s.EditionId == enterpriseEdition.Id)
        );
    }

    // ─── Provider-Agnostic Helpers ───────────────────────────────

    /// <summary>
    /// Query tenant IDs using the Entitlements DbContext's own connection (single-DB mode).
    /// Since the Tenants table exists in the same database, no cross-DB connection is needed.
    /// </summary>
    private static async Task<List<Guid>> QueryTenantIdsViaContext(
        EntitlementsDbContext context,
        DatabaseProvider provider
    )
    {
        var tenantIds = new List<Guid>();
        var conn = context.Database.GetDbConnection();
        var wasOpen = conn.State == System.Data.ConnectionState.Open;

        if (!wasOpen)
            await conn.OpenAsync();

        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = GetSelectTenantsQuery(provider);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tenantIds.Add(reader.GetGuid(0));
            }
        }
        finally
        {
            if (!wasOpen)
                await conn.CloseAsync();
        }

        return tenantIds;
    }

    /// <summary>
    /// Query tenant IDs via a separate provider-agnostic connection (multi-DB mode).
    /// Creates the appropriate DbConnection type based on the configured provider.
    /// </summary>
    private static async Task<List<Guid>> QueryTenantIdsViaSeparateConnection(
        string connectionString,
        DatabaseProvider provider
    )
    {
        var tenantIds = new List<Guid>();

        await using var connection = CreateConnection(provider, connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = GetSelectTenantsQuery(provider);

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tenantIds.Add(reader.GetGuid(0));
        }

        return tenantIds;
    }

    /// <summary>
    /// Create a provider-agnostic DbConnection.
    /// Supports SQL Server, Oracle, and PostgreSQL.
    /// </summary>
    private static DbConnection CreateConnection(DatabaseProvider provider, string connectionString)
    {
        return provider switch
        {
            DatabaseProvider.SqlServer => new Microsoft.Data.SqlClient.SqlConnection(
                connectionString
            ),
            DatabaseProvider.Oracle => new Oracle.ManagedDataAccess.Client.OracleConnection(
                connectionString
            ),
            DatabaseProvider.PostgreSql => new Npgsql.NpgsqlConnection(connectionString),
            _ => throw new NotSupportedException(
                $"Database provider '{provider}' is not supported for cross-module queries"
            ),
        };
    }

    /// <summary>
    /// Get the correct SELECT query for querying tenant IDs.
    /// Handles identifier quoting and boolean representation per provider.
    /// </summary>
    private static string GetSelectTenantsQuery(DatabaseProvider provider)
    {
        return provider switch
        {
            // SQL Server: [Brackets] for quoting, 0 for false
            DatabaseProvider.SqlServer => "SELECT [Id] FROM [Tenants] WHERE [IsDeleted] = 0",
            // Oracle: "Double quotes" for quoting, NUMBER(1) 0 for false
            DatabaseProvider.Oracle => "SELECT \"Id\" FROM \"Tenants\" WHERE \"IsDeleted\" = 0",
            // PostgreSQL: "Double quotes" for quoting, native boolean false
            DatabaseProvider.PostgreSql =>
                "SELECT \"Id\" FROM \"Tenants\" WHERE \"IsDeleted\" = false",
            _ => "SELECT \"Id\" FROM \"Tenants\" WHERE \"IsDeleted\" = 0",
        };
    }
}
