using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests;

/// <summary>
/// Wave 2 regression tests verifying live quota counter reconciliation in <c>QuotaCounterRepository.EnsureCounterAsync</c>
/// when no active reservation holds exist, and Standard edition <c>CRM.DataImport</c> feature parity.
/// </summary>
public sealed class QuotaEnsureCounterLiveReconciliationTests
{
    private const string ResourceType = "CRM.Leads.MaxCount";

    [Fact]
    public async Task EnsureCounterAsync_WhenReservedIsZero_ReconcilesDriftedUsedCountDownwardAndUpward()
    {
        var connStr = $"Data Source=file:quota-live-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var tenantId = Guid.NewGuid();
        await using (var schemaCtx = CreateContext(connStr, tenantId))
        {
            await schemaCtx.Database.EnsureCreatedAsync();
            schemaCtx
                .Set<QuotaCounter>()
                .Add(
                    new QuotaCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = ResourceType,
                        Used = 25,
                        Reserved = 0,
                        Max = 100,
                        PoolMax = -1,
                    }
                );
            await schemaCtx.SaveChangesAsync();
        }

        // Tenant deleted 18 leads -> live count is now 7 while Reserved == 0
        await using (var ctx = CreateContext(connStr, tenantId))
        {
            var repo = new QuotaCounterRepository(ctx, NullLogger<QuotaCounterRepository>.Instance);
            await repo.EnsureCounterAsync(tenantId, ResourceType, maxLimit: 100, currentUsed: 7);
        }

        await using (var verifyCtx = CreateContext(connStr, tenantId))
        {
            var afterDelete = await verifyCtx
                .Set<QuotaCounter>()
                .AsNoTracking()
                .SingleAsync(c => c.TenantId == tenantId && c.ResourceType == ResourceType);
            afterDelete.Used.Should().Be(7);
            afterDelete.Reserved.Should().Be(0);
        }

        // Tenant seeded 5 more leads out-of-band -> live count is now 12
        await using (var ctx = CreateContext(connStr, tenantId))
        {
            var repo = new QuotaCounterRepository(ctx, NullLogger<QuotaCounterRepository>.Instance);
            await repo.EnsureCounterAsync(tenantId, ResourceType, maxLimit: 150, currentUsed: 12);
        }

        await using (var verifyCtx = CreateContext(connStr, tenantId))
        {
            var afterSeed = await verifyCtx
                .Set<QuotaCounter>()
                .AsNoTracking()
                .SingleAsync(c => c.TenantId == tenantId && c.ResourceType == ResourceType);
            afterSeed.Used.Should().Be(12);
            afterSeed.Max.Should().Be(150);
        }
    }

    [Fact]
    public async Task EnsureCounterAsync_WhenActiveReservationsExist_UpdatesMaxWithoutOverwritingUsed()
    {
        var connStr = $"Data Source=file:quota-res-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var tenantId = Guid.NewGuid();
        await using (var schemaCtx = CreateContext(connStr, tenantId))
        {
            await schemaCtx.Database.EnsureCreatedAsync();
            schemaCtx
                .Set<QuotaCounter>()
                .Add(
                    new QuotaCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = ResourceType,
                        Used = 20,
                        Reserved = 4,
                        Max = 100,
                        PoolMax = -1,
                    }
                );
            await schemaCtx.SaveChangesAsync();
        }

        await using (var ctx = CreateContext(connStr, tenantId))
        {
            var repo = new QuotaCounterRepository(ctx, NullLogger<QuotaCounterRepository>.Instance);
            await repo.EnsureCounterAsync(tenantId, ResourceType, maxLimit: 250, currentUsed: 15);
        }

        await using (var verifyCtx = CreateContext(connStr, tenantId))
        {
            var counter = await verifyCtx
                .Set<QuotaCounter>()
                .AsNoTracking()
                .SingleAsync(c => c.TenantId == tenantId && c.ResourceType == ResourceType);
            counter.Max.Should().Be(250);
            counter.Reserved.Should().Be(4);
            counter.Used.Should().Be(20);
        }
    }

    [Fact]
    public void EditionSeeder_StandardTier_KeepsCrmDataImportDisabledConsistentWithDisabledCrmModule()
    {
        var catalog = new Dictionary<string, Feature>
        {
            ["CRM.Enabled"] = new()
            {
                Id = Guid.NewGuid(),
                Name = "CRM.Enabled",
                Module = "CRM",
                DisplayNameEn = "CRM",
                DisplayNameAr = "إدارة العلاقات",
                DefaultValue = "false",
            },
            ["CRM.DataImport"] = new()
            {
                Id = Guid.NewGuid(),
                Name = "CRM.DataImport",
                Module = "CRM",
                DisplayNameEn = "CRM Data Import",
                DisplayNameAr = "استيراد بيانات CRM",
                DefaultValue = "false",
            },
        };

        var standardValues = EditionSeeder.GetStandardFeatureValues(catalog);
        var crmEnabled = standardValues.Single(f => f.FeatureId == catalog["CRM.Enabled"].Id).Value;
        var crmDataImport = standardValues
            .Single(f => f.FeatureId == catalog["CRM.DataImport"].Id)
            .Value;

        crmEnabled.Should().Be("false");
        crmDataImport.Should().Be("false");
    }

    private static PostgreSqlEntitlementsDbContext CreateContext(
        string connectionString,
        Guid tenantId
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connectionString)
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
    }
}
