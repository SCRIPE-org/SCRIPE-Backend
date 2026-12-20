using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// Verifies RLS elevation scopes on <see cref="FeatureChecker"/>,
/// <see cref="SubscriptionStatusProvider"/>, <see cref="QuotaCounterRepository"/> pooled quota
/// checks, <see cref="QuotaCounterService"/>, and <see cref="SubscriptionDashboardProviderImpl"/>.
/// </summary>
public sealed class QuotaPoolAndFeatureCheckerRlsTests
{
    [Fact]
    public async Task FeatureChecker_ElevatesIdentityResolution_OnColdLoadAndTierLookup()
    {
        var tenantId = Guid.NewGuid();
        var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memoryCache, NullLogger<FeatureCache>.Instance);
        var featureRepo = Substitute.For<IFeatureRepository>();
        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        featureRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns([
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Access",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "true",
                    Module = "CRM",
                },
            ]);
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);
        subRepo
            .GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Edition = new Edition
                    {
                        Id = Guid.NewGuid(),
                        Name = "Pro",
                        TierLevel = 3,
                    },
                },
            ]);

        var services = new ServiceCollection();
        services.AddScoped(_ => featureRepo);
        services.AddScoped(_ => overrideRepo);
        services.AddScoped(_ => subRepo);
        services.AddScoped(_ => elevation);
        using var sp = services.BuildServiceProvider();

        var sut = new FeatureChecker(cache, sp, NullLogger<FeatureChecker>.Instance);

        var enabled = await sut.IsEnabledAsync(tenantId, "CRM.Access");
        var enabledCached = await sut.IsEnabledAsync(tenantId, "CRM.Access");
        var tier = await sut.GetTenantTierLevelAsync(tenantId);

        enabled.Should().BeTrue();
        enabledCached.Should().BeTrue();
        tier.Should().Be(3);

        // Exactly 2 elevations: 1 for cold feature load (warm hit skips DB), 1 for tier lookup.
        elevation.Received(2).Begin(RlsElevationReason.IdentityResolution, Arg.Any<string>());
        handle.Received(2).Dispose();
    }

    [Fact]
    public async Task SubscriptionStatusProvider_ElevatesIdentityResolution_ToPreventCachePoisoning()
    {
        var tenantId = Guid.NewGuid();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo
            .GetAllForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Status = SubscriptionStatus.Active,
                    Edition = new Edition { Id = Guid.NewGuid(), Name = "Enterprise" },
                },
            ]);
        var editionRepo = Substitute.For<IEditionRepository>();
        var cache = new FeatureCache(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<FeatureCache>.Instance
        );
        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var sut = new SubscriptionStatusProvider(subRepo, editionRepo, cache, elevation);

        var info = await sut.GetTenantSubscriptionInfoAsync(tenantId);
        info.Should().NotBeNull();
        info!.EditionName.Should().Be("Enterprise");
        elevation.Received(1).Begin(RlsElevationReason.IdentityResolution, Arg.Any<string>());
        handle.Received(1).Dispose();
    }

    [Fact]
    public async Task QuotaCounterRepository_PooledQuotaCheck_ElevatesPlatformCrossTenantAndEnforcesPoolMax()
    {
        var rootTenantId = Guid.NewGuid();
        var childA = Guid.NewGuid();
        var childB = Guid.NewGuid();

        await using var harness = new QuotaCounterTestHarness();
        await harness.SeedCounterAsync(
            rootTenantId,
            "admin",
            used: 2,
            reserved: 0,
            max: 10,
            poolRootTenantId: rootTenantId,
            poolMax: 5
        );
        await harness.SeedCounterAsync(
            childA,
            "admin",
            used: 2,
            reserved: 0,
            max: 10,
            poolRootTenantId: rootTenantId,
            poolMax: 5
        );
        await harness.SeedCounterAsync(
            childB,
            "admin",
            used: 1,
            reserved: 0,
            max: 10,
            poolRootTenantId: rootTenantId,
            poolMax: 5
        );

        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        await using var db = harness.CreateContext(childA);
        var repo = new QuotaCounterRepository(
            db,
            NullLogger<QuotaCounterRepository>.Instance,
            elevation
        );

        // Pool total = 2 + 2 + 1 = 5 >= PoolMax (5), so childA must be denied even though childA.Used (2) < Max (10).
        var allowed = await repo.TryReserveSlotAsync(childA, "admin");
        allowed.Should().BeFalse();

        var leaseOutcome = await repo.TryReserveSlotsAsync(
            childA,
            "admin",
            count: 1,
            ttl: TimeSpan.FromMinutes(5),
            correlationKey: "corr-pool-1"
        );
        leaseOutcome.Allowed.Should().BeFalse();

        var snapshot = await repo.GetQuotaStatusAsync(childA, "admin");
        snapshot.PoolMax.Should().Be(5);
        snapshot.PoolUsage.Should().Be(5);
        snapshot.RemainingSlots.Should().Be(0);

        elevation.Received(3).Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        handle.Received(3).Dispose();
    }

    [Fact]
    public async Task QuotaCounterService_GetPoolStatusAsync_ElevatesPlatformCrossTenantForRootLookup()
    {
        var rootTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var repo = Substitute.For<IQuotaCounterRepository>();
        repo.GetAsync(childTenantId, "admin", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaCounter { TenantId = childTenantId, PoolRootTenantId = rootTenantId }
            );
        repo.GetAsync(rootTenantId, "admin", Arg.Any<CancellationToken>())
            .Returns(new QuotaCounter { TenantId = rootTenantId, PoolMax = 25 });
        repo.GetPoolUsageAsync(rootTenantId, "admin", Arg.Any<CancellationToken>()).Returns(12);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var services = new ServiceCollection();
        services.AddScoped(_ => repo);
        services.AddScoped(_ => elevation);
        using var sp = services.BuildServiceProvider();

        var sut = new QuotaCounterService(sp, NullLogger<QuotaCounterService>.Instance);
        var status = await sut.GetPoolStatusAsync(childTenantId, "admin");

        status.Should().NotBeNull();
        status!.PoolUsed.Should().Be(12);
        status.PoolMax.Should().Be(25);
        elevation.Received(1).Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        handle.Received(1).Dispose();
    }

    [Fact]
    public async Task SubscriptionDashboardProvider_ElevatesPlatformCrossTenantOnlyForPlatformAdmin()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([]);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var caller = FakeCurrentUser.SystemProtectedAdmin().WithId(Guid.NewGuid());
        var sut = new SubscriptionDashboardProviderImpl(repo, caller, null, elevation);

        await sut.GetKpisAsync(null, CancellationToken.None);

        elevation.Received(1).Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        handle.Received(1).Dispose();
    }
}
