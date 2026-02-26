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
/// Uses raw SQL to query tenant IDs from the shared database,
/// avoiding cross-module assembly references (Entitlements → Identity).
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

        // 3. Get tenant IDs from the IDENTITY database (different schema/user).
        //    The Tenants table lives in the Identity DB (Database:ConnectionString),
        //    NOT in the Entitlements DB (Database:Modules:Entitlements:ConnectionString).
        //    Since IHostedService instances may run concurrently (.NET 8+),
        //    the Identity module's migration may not have completed yet — retry with delay.
        var tenantIds = new List<Guid>();
        const int maxRetries = 5;
        const int retryDelayMs = 3000; // 3 seconds between retries

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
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

                // Create a direct connection to the Identity database (Oracle)
                await using var connection = new Oracle.ManagedDataAccess.Client.OracleConnection(
                    identityConnectionString
                );
                await connection.OpenAsync();

                using var command = connection.CreateCommand();
                // Oracle stores boolean as NUMBER(1): 0 = false
                command.CommandText = "SELECT \"Id\" FROM \"Tenants\" WHERE \"IsDeleted\" = 0";

                using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    tenantIds.Add(reader.GetGuid(0));
                }

                // Success — break out of retry loop
                break;
            }
            catch (Exception ex) when (attempt < maxRetries)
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

        var editionByName = editions.ToDictionary(e => e.Name.ToLower(), e => e);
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
                    Type = SubscriptionType.Lifetime,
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
}
