using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies that <see cref="IntegrationsDbContext"/> enforces exact tenant isolation on
/// <see cref="WebhookDeliveryLog"/> so tenant contexts never read platform-global
/// (<c>Subscription.TenantId == null</c>) or foreign-tenant webhook delivery logs.
/// </summary>
public sealed class WebhookDeliveryLogTenantFilterTests
{
    [Fact]
    public async Task TenantContext_ExcludesPlatformGlobalAndForeignTenantDeliveryLogs()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var platformSubId = Guid.NewGuid();
        var tenantASubId = Guid.NewGuid();
        var tenantBSubId = Guid.NewGuid();

        await SeedAsync(dbName, platformSubId, tenantASubId, tenantBSubId, tenantA, tenantB);

        var tenantAUser = Substitute.For<ICurrentUser>();
        tenantAUser.TenantId.Returns(tenantA);

        await using var tenantADb = CreateDb(dbName, tenantAUser);
        var visibleLogs = await tenantADb.WebhookDeliveryLogs.AsNoTracking().ToListAsync();

        visibleLogs.Should().ContainSingle();
        visibleLogs[0].SubscriptionId.Should().Be(tenantASubId);
    }

    [Fact]
    public async Task PlatformContextWithoutIgnoreQueryFilters_SeesOnlyPlatformGlobalDeliveryLogs()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var platformSubId = Guid.NewGuid();
        var tenantASubId = Guid.NewGuid();
        var tenantBSubId = Guid.NewGuid();

        await SeedAsync(dbName, platformSubId, tenantASubId, tenantBSubId, tenantA, tenantB);

        var platformUser = Substitute.For<ICurrentUser>();
        platformUser.TenantId.Returns((Guid?)null);

        await using var platformDb = CreateDb(dbName, platformUser);
        var visibleLogs = await platformDb.WebhookDeliveryLogs.AsNoTracking().ToListAsync();

        visibleLogs.Should().ContainSingle();
        visibleLogs[0].SubscriptionId.Should().Be(platformSubId);
    }

    [Fact]
    public async Task BackgroundJobsUsingIgnoreQueryFilters_RetainFullVisibilityAcrossAllTenants()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var platformSubId = Guid.NewGuid();
        var tenantASubId = Guid.NewGuid();
        var tenantBSubId = Guid.NewGuid();

        await SeedAsync(dbName, platformSubId, tenantASubId, tenantBSubId, tenantA, tenantB);

        var backgroundUser = Substitute.For<ICurrentUser>();
        backgroundUser.TenantId.Returns((Guid?)null);

        await using var bgDb = CreateDb(dbName, backgroundUser);
        var allLogs = await bgDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync();

        allLogs.Should().HaveCount(3);
    }

    private static SqlServerIntegrationsDbContext CreateDb(string dbName, ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new SqlServerIntegrationsDbContext(options, new DatabaseOptions(), currentUser);
    }

    private static async Task SeedAsync(
        string dbName,
        Guid platformSubId,
        Guid tenantASubId,
        Guid tenantBSubId,
        Guid tenantA,
        Guid tenantB
    )
    {
        var seedUser = Substitute.For<ICurrentUser>();
        seedUser.TenantId.Returns((Guid?)null);

        await using var db = CreateDb(dbName, seedUser);

        var platformSub = new WebhookSubscription
        {
            Id = platformSubId,
            TenantId = null,
            Url = "https://platform-hook.example.com/events",
            Secret = "secret-platform-00000000000000000000000000000000",
            Events = ["tenant.created"],
        };
        var tenantASub = new WebhookSubscription
        {
            Id = tenantASubId,
            TenantId = tenantA,
            Url = "https://tenant-a.example.com/events",
            Secret = "secret-tenant-a-00000000000000000000000000000000",
            Events = ["invoice.paid"],
        };
        var tenantBSub = new WebhookSubscription
        {
            Id = tenantBSubId,
            TenantId = tenantB,
            Url = "https://tenant-b.example.com/events",
            Secret = "secret-tenant-b-00000000000000000000000000000000",
            Events = ["invoice.paid"],
        };

        db.WebhookSubscriptions.AddRange(platformSub, tenantASub, tenantBSub);
        db.WebhookDeliveryLogs.AddRange(
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = platformSubId,
                TenantId = platformSub.TenantId,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "tenant.created",
                PayloadJson = "{\"secret\":\"platform\"}",
                RequestUrl = platformSub.Url,
                EventTenantId = tenantB,
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = tenantASubId,
                TenantId = tenantASub.TenantId,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.paid",
                PayloadJson = "{\"tenant\":\"A\"}",
                RequestUrl = tenantASub.Url,
                EventTenantId = tenantA,
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = tenantBSubId,
                TenantId = tenantBSub.TenantId,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.paid",
                PayloadJson = "{\"tenant\":\"B\"}",
                RequestUrl = tenantBSub.Url,
                EventTenantId = tenantB,
            }
        );

        await db.SaveChangesAsync();
    }
}
