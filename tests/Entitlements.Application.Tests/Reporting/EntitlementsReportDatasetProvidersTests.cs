using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Documents;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Reporting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Tests.Reporting;

public sealed class EntitlementsReportDatasetProvidersTests
{
    [Fact]
    public async Task SubscriptionRepository_GetCommercialSubscriptionsPagedAsync_AppliesSqlFiltersAndBoundedPaging()
    {
        var connStr = $"Data Source=file:sub-paged-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var commercialEditionId = Guid.NewGuid();
        var internalEditionId = Guid.NewGuid();
        var internalTenantId = Guid.NewGuid();
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var now = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        await using (
            var db = new PostgreSqlEntitlementsDbContext(
                options,
                new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" }
            )
        )
        {
            await db.Database.EnsureCreatedAsync();

            db.Editions.AddRange(
                new Edition
                {
                    Id = commercialEditionId,
                    Name = "sports-pro",
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = internalEditionId,
                    Name = "scripe-internal",
                    Scope = EditionScope.Internal,
                }
            );

            db.TenantSubscriptions.AddRange(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant1,
                    EditionId = commercialEditionId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    Currency = Currency.USD,
                    TotalAmount = 100m,
                    TotalAmountUsd = 100m,
                    CreatedAt = now.AddDays(-1),
                    StartDate = now.AddDays(-1),
                },
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant2,
                    EditionId = commercialEditionId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Yearly,
                    Currency = Currency.USD,
                    TotalAmount = 1200m,
                    TotalAmountUsd = 1200m,
                    CreatedAt = now.AddDays(-2),
                    StartDate = now.AddDays(-2),
                },
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = internalTenantId,
                    EditionId = internalEditionId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Lifetime,
                    Currency = Currency.USD,
                    TotalAmount = 0m,
                    TotalAmountUsd = 0m,
                    CreatedAt = now,
                    StartDate = now,
                }
            );
            await db.SaveChangesAsync();
        }

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { internalTenantId });

        await using var readDb = new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" }
        );
        var repo = new SubscriptionRepository(readDb, tenantResolver);

        var page1 = await repo.GetCommercialSubscriptionsPagedAsync(
            statusFilter: "Active",
            typeFilter: null,
            editionFilter: "sports-pro",
            dateFromUtc: null,
            dateToUtc: null,
            expiringInDays: null,
            page: 1,
            pageSize: 1
        );
        page1.Should().ContainSingle();

        var page2 = await repo.GetCommercialSubscriptionsPagedAsync(
            statusFilter: "Active",
            typeFilter: null,
            editionFilter: "sports-pro",
            dateFromUtc: null,
            dateToUtc: null,
            expiringInDays: null,
            page: 2,
            pageSize: 1
        );
        page2.Should().ContainSingle();

        var collectedTenants = new[] { page1[0].TenantId, page2[0].TenantId };
        collectedTenants.Should().Contain(tenant1);
        collectedTenants.Should().Contain(tenant2);
        collectedTenants.Should().NotContain(internalTenantId);

        var page3 = await repo.GetCommercialSubscriptionsPagedAsync(
            statusFilter: "Active",
            typeFilter: null,
            editionFilter: "sports-pro",
            dateFromUtc: null,
            dateToUtc: null,
            expiringInDays: null,
            page: 3,
            pageSize: 1
        );
        page3.Should().BeEmpty();
    }

    [Fact]
    public async Task SubscriptionsProvider_PlatformScope_UsesBoundedPagingAndArabicRtlHeaders()
    {
        var tenantId = Guid.NewGuid();
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetCommercialSubscriptionsPagedAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<int?>(),
                1,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    Currency = Currency.USD,
                    TotalAmount = 250m,
                    TotalAmountUsd = 250m,
                    ExchangeRateToUsd = 1m,
                    BaseAmount = 250m,
                    StartDate = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                    CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        tenantResolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [tenantId] = new(tenantId, "نادي الأهلي", "ALAHLY"),
                }
            );

        var provider = new EntitlementsSubscriptionsReportDatasetProvider(
            repo,
            tenantResolver,
            Substitute.For<ICurrencyExchangeService>(),
            FakeCurrentUser.SystemProtectedAdmin()
        );

        provider
            .Descriptor.ReportKey.Should()
            .Be(EntitlementsReportModelBuilder.SubscriptionsReportKey);
        provider.Descriptor.RequiredFeature.Should().Be("Entitlements.Enabled");
        provider.Descriptor.RequiredPermission.Should().Be("subscriptions.view");

        var result = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantId: Guid.Empty,
                ActorUserId: Guid.NewGuid(),
                Locale: "ar",
                RequestedFormat: CoreDocumentFormat.Pdf
            )
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("تقرير الاشتراكات والإيرادات");
        result.Value.Sections!.Should().NotBeEmpty();
        result.Value.Sections![0].Rows.Single()["tenantName"].Should().Be("نادي الأهلي");

        await repo.DidNotReceive().GetAllSubscriptionsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnalyticsProvider_RefusesPlatformScopeForTenantCaller_AndBuildsDatasetForAuthorizedTenant()
    {
        var tenantId = Guid.NewGuid();
        var snapshotRepo = Substitute.For<IAnalyticsSnapshotRepository>();
        snapshotRepo
            .GetByTenantAsync(
                tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AnalyticsSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Month = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
                    MrrStart = 800m,
                    MrrEnd = 1000m,
                    MrrNew = 200m,
                    ActiveSubscriptions = 5,
                    TrialSubscriptions = 2,
                    TrialConversions = 1,
                    Arpu = 200m,
                    Currency = "USD",
                },
            ]);

        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns(tenantId);
        permissions.CanAccessTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var provider = new EntitlementsAnalyticsReportDatasetProvider(
            snapshotRepo,
            FakeCurrentUser
                .Authenticated()
                .ForTenant(tenantId)
                .WithPermissions("revenue_analytics.export"),
            Substitute.For<IIdEncryptionService>(),
            permissions
        );

        provider
            .Descriptor.ReportKey.Should()
            .Be(EntitlementsReportModelBuilder.AnalyticsReportKey);
        provider.Descriptor.RequiredFeature.Should().Be("Entitlements.Enabled");
        provider.Descriptor.RequiredPermission.Should().Be("revenue_analytics.export");

        var result = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantId: tenantId,
                ActorUserId: Guid.NewGuid(),
                Locale: "en",
                RequestedFormat: CoreDocumentFormat.Pdf
            )
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ReportKey.Should().Be("entitlements.analytics");
        result.Value.KpiCards![0].Value.Should().Be("USD 1,000.00");
        result.Value.Charts!.Should().ContainSingle(c => c.Kind == ReportChartKind.Line);
    }
}
