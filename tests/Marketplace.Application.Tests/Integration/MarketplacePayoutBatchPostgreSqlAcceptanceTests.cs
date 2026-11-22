using System.Net;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Marketplace.Application.Services;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using Marketplace.Infrastructure.BackgroundJobs;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;

namespace Marketplace.Application.Tests.Integration;

public sealed class MarketplacePayoutBatchPostgreSqlAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_MARKETPLACE_PAYOUT_PG_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_MARKETPLACE_PAYOUT_20261023_TEST";

    [MarketplacePostgreSqlFact]
    public async Task Batch_uses_completed_purchase_date_and_currency_and_is_period_idempotent()
    {
        var connectionString = RequireApprovedConnection();
        var now = DateTime.UtcNow;
        var periodStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(
            -1
        );
        var nextPeriodStart = periodStart.AddMonths(1);
        var periodEnd = nextPeriodStart.AddTicks(-1);
        var firstDeveloperId = Guid.NewGuid();
        var secondDeveloperId = Guid.NewGuid();
        var firstTenantId = Guid.NewGuid();
        var secondTenantId = Guid.NewGuid();
        var firstListingId = Guid.NewGuid();
        var secondListingId = Guid.NewGuid();
        var purchaseTenantIds = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
        var schemaReady = false;

        try
        {
            await using (var migrationContext = CreateContext(connectionString))
                await migrationContext.Database.MigrateAsync();
            schemaReady = true;

            await using (var seedContext = CreateContext(connectionString))
            {
                seedContext.DeveloperProfiles.AddRange(
                    CreateDeveloper(firstDeveloperId, firstTenantId),
                    CreateDeveloper(secondDeveloperId, secondTenantId)
                );
                seedContext.AppListings.AddRange(
                    CreateListing(firstListingId, firstDeveloperId),
                    CreateListing(secondListingId, secondDeveloperId)
                );
                seedContext.DeveloperPayouts.Add(
                    new DeveloperPayout
                    {
                        Id = Guid.NewGuid(),
                        DeveloperProfileId = secondDeveloperId,
                        GrossAmount = 5m,
                        CommissionRate = 0.2m,
                        CommissionAmount = 1m,
                        Amount = 4m,
                        Currency = "EUR",
                        PeriodStart = periodStart,
                        PeriodEnd = periodEnd,
                        Status = PayoutStatus.Paid,
                        ConcurrencyStamp = Guid.NewGuid(),
                    }
                );

                seedContext.AppPurchases.AddRange(
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[0],
                        periodStart.AddDays(1),
                        now,
                        100m,
                        "USD",
                        "Completed"
                    ),
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[1],
                        periodStart.AddDays(2),
                        now,
                        25m,
                        "USD",
                        "Completed"
                    ),
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[2],
                        periodStart.AddDays(3),
                        now,
                        40m,
                        "EUR",
                        "Completed"
                    ),
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[3],
                        periodStart.AddDays(4),
                        now,
                        1000m,
                        "USD",
                        "Refunded"
                    ),
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[4],
                        periodStart.AddDays(5),
                        now,
                        800m,
                        "USD",
                        "Pending"
                    ),
                    CreatePurchase(
                        firstListingId,
                        purchaseTenantIds[5],
                        nextPeriodStart.AddDays(1),
                        periodStart.AddDays(6),
                        500m,
                        "USD",
                        "Completed"
                    ),
                    CreatePurchase(
                        secondListingId,
                        purchaseTenantIds[6],
                        periodStart.AddDays(7),
                        now,
                        60m,
                        "USD",
                        "Completed"
                    )
                );

                await seedContext.SaveChangesAsync();
            }

            await using (var jobContext = CreateContext(connectionString))
            {
                var job = CreateJob(jobContext);
                await job.ExecuteAsync();
                await job.ExecuteAsync();
            }

            await using (var assertionContext = CreateContext(connectionString))
            {
                var payouts = await assertionContext
                    .DeveloperPayouts.AsNoTracking()
                    .Where(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd)
                    .ToListAsync();

                Assert.Equal(4, payouts.Count); // Three new currency-specific payouts plus the pre-existing EUR payout.

                var firstDeveloperUsd = Assert.Single(
                    payouts,
                    p => p.DeveloperProfileId == firstDeveloperId && p.Currency == "USD"
                );
                Assert.Equal(125m, firstDeveloperUsd.GrossAmount);
                Assert.Equal(25m, firstDeveloperUsd.CommissionAmount);
                Assert.Equal(100m, firstDeveloperUsd.Amount);

                var firstDeveloperEur = Assert.Single(
                    payouts,
                    p => p.DeveloperProfileId == firstDeveloperId && p.Currency == "EUR"
                );
                Assert.Equal(40m, firstDeveloperEur.GrossAmount);
                Assert.Equal(32m, firstDeveloperEur.Amount);

                var secondDeveloperUsd = Assert.Single(
                    payouts,
                    p => p.DeveloperProfileId == secondDeveloperId && p.Currency == "USD"
                );
                Assert.Equal(60m, secondDeveloperUsd.GrossAmount);
                Assert.Equal(48m, secondDeveloperUsd.Amount);

                Assert.Single(
                    payouts,
                    p =>
                        p.DeveloperProfileId == secondDeveloperId
                        && p.Currency == "EUR"
                        && p.Amount == 4m
                );
            }

            await using (var duplicateContext = CreateContext(connectionString))
            {
                duplicateContext.DeveloperPayouts.Add(
                    new DeveloperPayout
                    {
                        Id = Guid.NewGuid(),
                        DeveloperProfileId = firstDeveloperId,
                        GrossAmount = 125m,
                        CommissionRate = 0.2m,
                        CommissionAmount = 25m,
                        Amount = 100m,
                        Currency = "USD",
                        PeriodStart = periodStart,
                        PeriodEnd = periodEnd,
                        Status = PayoutStatus.Pending,
                        ConcurrencyStamp = Guid.NewGuid(),
                    }
                );

                await Assert.ThrowsAsync<DbUpdateException>(() =>
                    duplicateContext.SaveChangesAsync()
                );
            }
        }
        finally
        {
            if (schemaReady)
            {
                await using var cleanupContext = CreateContext(connectionString);
                await cleanupContext
                    .DeveloperPayouts.IgnoreQueryFilters()
                    .Where(p =>
                        p.DeveloperProfileId == firstDeveloperId
                        || p.DeveloperProfileId == secondDeveloperId
                    )
                    .ExecuteDeleteAsync();
                await cleanupContext
                    .AppPurchases.IgnoreQueryFilters()
                    .Where(p => purchaseTenantIds.Contains(p.TenantId))
                    .ExecuteDeleteAsync();
                await cleanupContext
                    .AppListings.IgnoreQueryFilters()
                    .Where(p => p.Id == firstListingId || p.Id == secondListingId)
                    .ExecuteDeleteAsync();
                await cleanupContext
                    .DeveloperProfiles.IgnoreQueryFilters()
                    .Where(p => p.Id == firstDeveloperId || p.Id == secondDeveloperId)
                    .ExecuteDeleteAsync();
            }
        }
    }

    private static PayoutBatchJob CreateJob(MarketplaceDbContext context)
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(-1));

        var settingsRepository = Substitute.For<IMarketplaceCommissionSettingsRepository>();
        settingsRepository
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<MarketplaceCommissionSettings?>(
                    new MarketplaceCommissionSettings { GlobalCommissionRate = 0.2m }
                )
            );

        return new PayoutBatchJob(
            context,
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance),
            new MarketplaceCommissionRateResolver(featureChecker, settingsRepository),
            NullLogger<PayoutBatchJob>.Instance
        );
    }

    private static DeveloperProfile CreateDeveloper(Guid id, Guid tenantId) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            DeveloperName = $"Test developer {id:N}",
            Website = "https://example.invalid",
            SupportEmail = $"{id:N}@example.invalid",
            Bio = "Synthetic PostgreSQL payout acceptance fixture.",
            StripeConnectAccountId = string.Empty,
        };

    private static AppListing CreateListing(Guid id, Guid developerId) =>
        new()
        {
            Id = id,
            PluginId = Guid.NewGuid(),
            DeveloperProfileId = developerId,
            Name = $"Test listing {id:N}",
            Tagline = "Synthetic test listing",
            Description = "Synthetic PostgreSQL payout acceptance fixture.",
            Version = "1.0.0",
        };

    private static AppPurchase CreatePurchase(
        Guid listingId,
        Guid tenantId,
        DateTime purchaseDate,
        DateTime createdAt,
        decimal amount,
        string currency,
        string status
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AppListingId = listingId,
            TenantId = tenantId,
            PurchaseDate = purchaseDate,
            CreatedAt = createdAt,
            AmountPaid = amount,
            Currency = currency,
            Status = status,
        };

    private static PostgreSqlMarketplaceDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlMarketplaceDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlMarketplaceDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        return new PostgreSqlMarketplaceDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString }
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved Marketplace PostgreSQL scratch."
            );

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
            throw new InvalidOperationException(
                "Marketplace payout acceptance requires the exact approved loopback scratch database."
            );

        return connectionString;
    }

    private sealed class MarketplacePostgreSqlFactAttribute : FactAttribute
    {
        public MarketplacePostgreSqlFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip =
                    "Requires the explicitly configured disposable Marketplace PostgreSQL scratch database.";
        }
    }
}
