using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Identity.Application.Queries.Dashboard;
using Identity.Application.Queries.Public;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security &amp; commercial-isolation tests proving that internal tenants (<c>SCRIPE</c>)
/// are excluded from Connect/CRM customer search, public platform stats, platform dashboard tenant
/// counts, and default superadmin commercial catalog tenant resolution when customer tenants exist.
/// </summary>
public sealed class InternalTenantCommercialExclusionTests
{
    private static Tenant CreateTenant(
        Guid id,
        string name,
        string code,
        TenantKind kind,
        bool isActive = true,
        bool isSuspended = false,
        int hierarchyLevel = 0,
        bool isDeleted = false
    ) =>
        new()
        {
            Id = id,
            Name = name,
            Code = code,
            Kind = kind,
            IsActive = isActive,
            IsSuspended = isSuspended,
            IsDeleted = isDeleted,
            HierarchyLevel = hierarchyLevel,
            HierarchyPath = $"/{id}/",
        };

    [Fact]
    public async Task TenantInfoResolver_SearchAsync_ExcludesInternalTenant_WhileGetPagedAsyncPreservesAllTenantsForBackfills()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var ctx = IdentityTestDbContextFactory.Create(null, dbName);

        var scripe = CreateTenant(
            InternalTenantConstants.ScripeTenantId,
            "SCRIPE",
            "SCRIPE",
            TenantKind.Internal,
            isActive: true
        );
        var acme = CreateTenant(
            Guid.NewGuid(),
            "Acme Sports",
            "ACME",
            TenantKind.Customer,
            isActive: true
        );
        var inactiveCustomer = CreateTenant(
            Guid.NewGuid(),
            "Paused Sports",
            "PAUSED",
            TenantKind.Customer,
            isActive: false
        );

        await ctx.Tenants.AddRangeAsync(scripe, acme, inactiveCustomer);
        await ctx.SaveChangesAsync();

        var repo = new TenantRepository(ctx);
        var resolver = new TenantInfoResolver(repo);

        var searchScripe = await resolver.SearchAsync("SCRIPE", 20, CancellationToken.None);
        searchScripe.Should().BeEmpty();

        var searchAll = await resolver.SearchAsync(null, 20, CancellationToken.None);
        searchAll.Select(t => t.Id).Should().Contain(acme.Id);
        searchAll.Select(t => t.Id).Should().NotContain(InternalTenantConstants.ScripeTenantId);

        var searchLowercase = await resolver.SearchAsync("acme", 20, CancellationToken.None);
        searchLowercase.Should().ContainSingle(t => t.Id == acme.Id);

        // Backfill contract must remain intact for CRM/CustomFields seeders
        var (paged, totalCount) = await resolver.GetPagedAsync(1, 20, CancellationToken.None);
        totalCount.Should().Be(3);
        paged.Select(t => t.Id).Should().Contain(InternalTenantConstants.ScripeTenantId);

        var internalIds = await resolver.GetInternalTenantIdsAsync(CancellationToken.None);
        internalIds.Should().ContainSingle(id => id == InternalTenantConstants.ScripeTenantId);
    }

    [Fact]
    public async Task GetPublicPlatformStats_ExcludesInternalAndInactiveTenants()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var ctx = IdentityTestDbContextFactory.Create(null, dbName);

        await ctx.Tenants.AddRangeAsync(
            CreateTenant(
                InternalTenantConstants.ScripeTenantId,
                "SCRIPE",
                "SCRIPE",
                TenantKind.Internal,
                isActive: true
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Al Ahly SC",
                "ALAHLY",
                TenantKind.Customer,
                isActive: true
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Inactive Club",
                "INACT",
                TenantKind.Customer,
                isActive: false
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Suspended Club",
                "SUSP",
                TenantKind.Customer,
                isActive: true,
                isSuspended: true
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Deleted Club",
                "DEL",
                TenantKind.Customer,
                isActive: true,
                isDeleted: true
            )
        );
        await ctx.SaveChangesAsync();

        var handler = new GetPublicPlatformStatsQueryHandler(new TenantRepository(ctx));
        var result = await handler.Handle(
            new GetPublicPlatformStatsQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveTenants.Should().Be(1);
    }

    [Fact]
    public async Task GetDashboardSummary_PlatformRoot_ExcludesInternalTenantFromTenantCounts()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var ctx = IdentityTestDbContextFactory.Create(null, dbName);

        await ctx.Tenants.AddRangeAsync(
            CreateTenant(
                InternalTenantConstants.ScripeTenantId,
                "SCRIPE",
                "SCRIPE",
                TenantKind.Internal,
                isActive: true
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Al Ahly SC",
                "ALAHLY",
                TenantKind.Customer,
                isActive: true
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Zamalek SC",
                "ZAMALEK",
                TenantKind.Customer,
                isActive: false
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Deleted Club",
                "DEL",
                TenantKind.Customer,
                isActive: true,
                isDeleted: true
            )
        );
        await ctx.SaveChangesAsync();

        var adminRepo = Substitute.For<IAdminRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var auditRepo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("dashboard.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var subDashboard = Substitute.For<ISubscriptionDashboardProvider>();
        subDashboard
            .GetKpisAsync(Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(new SubscriptionKpiDto(250m, 2, 1));

        var tenantRepo = new TenantRepository(ctx);
        (await tenantRepo.CountAsync(null, CancellationToken.None)).Should().Be(3);

        var handler = new GetDashboardSummaryQueryHandler(
            adminRepo,
            userRepo,
            tenantRepo,
            roleRepo,
            auditRepo,
            dataScope,
            subDashboard
        );

        var result = await handler.Handle(new GetDashboardSummaryQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalTenants.Should().Be(2);
        result.Value.ActiveTenants.Should().Be(1);
        result.Value.TotalMrrUsd.Should().Be(250m);
        result.Value.TotalActiveSubscriptions.Should().Be(2);
    }

    [Fact]
    public async Task AdminPermissionCache_GetDefaultTenantIdAsync_PrefersActiveCustomerOverAlphabeticallyEarlierInternalTenant()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var setupCtx = IdentityTestDbContextFactory.Create(null, dbName);

        // "SCRIPE" sorts alphabetically before "Zamalek SC" at HierarchyLevel == 0.
        var customerId = Guid.NewGuid();
        await setupCtx.Tenants.AddRangeAsync(
            CreateTenant(
                InternalTenantConstants.ScripeTenantId,
                "SCRIPE",
                "SCRIPE",
                TenantKind.Internal,
                isActive: true,
                hierarchyLevel: 0
            ),
            CreateTenant(
                Guid.NewGuid(),
                "AA Inactive Customer",
                "INACT",
                TenantKind.Customer,
                isActive: false,
                hierarchyLevel: 0
            ),
            CreateTenant(
                customerId,
                "Zamalek SC",
                "ZAMALEK",
                TenantKind.Customer,
                isActive: true,
                hierarchyLevel: 0
            )
        );
        await setupCtx.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddScoped<ITenantRepository>(_ => new TenantRepository(
            IdentityTestDbContextFactory.Create(null, dbName)
        ));
        await using var sp = services.BuildServiceProvider();

        var cache = new AdminPermissionCache(
            sp.GetRequiredService<IMemoryCache>(),
            sp,
            NullLogger<AdminPermissionCache>.Instance
        );

        var resolved = await cache.GetDefaultTenantIdAsync(CancellationToken.None);
        resolved.Should().Be(customerId);
    }

    [Fact]
    public async Task AdminPermissionCache_GetDefaultTenantIdAsync_FallsBackToActiveInternalTenant_OnlyWhenZeroActiveCustomersExist()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var setupCtx = IdentityTestDbContextFactory.Create(null, dbName);

        await setupCtx.Tenants.AddRangeAsync(
            CreateTenant(
                InternalTenantConstants.ScripeTenantId,
                "SCRIPE",
                "SCRIPE",
                TenantKind.Internal,
                isActive: true,
                hierarchyLevel: 0
            ),
            CreateTenant(
                Guid.NewGuid(),
                "Suspended Customer",
                "SUSP",
                TenantKind.Customer,
                isActive: true,
                isSuspended: true,
                hierarchyLevel: 0
            )
        );
        await setupCtx.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddScoped<ITenantRepository>(_ => new TenantRepository(
            IdentityTestDbContextFactory.Create(null, dbName)
        ));
        await using var sp = services.BuildServiceProvider();

        var cache = new AdminPermissionCache(
            sp.GetRequiredService<IMemoryCache>(),
            sp,
            NullLogger<AdminPermissionCache>.Instance
        );

        var resolved = await cache.GetDefaultTenantIdAsync(CancellationToken.None);
        resolved.Should().Be(InternalTenantConstants.ScripeTenantId);
    }
}
