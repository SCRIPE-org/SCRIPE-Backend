using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace Entitlements.Application.Tests;

public sealed class SubscriptionDashboardIsolationTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void GetSubscriptionDashboardQuery_ShouldRequireDashboardFeature()
    {
        var query = new GetSubscriptionDashboardQuery();
        query.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)query).RequiredFeatureName.Should().Be("Identity.Dashboard.Enabled");
    }

    [Fact]
    public async Task GetKpisAsync_WithEmptyTenantIds_ReturnsZerosWithoutQueryingRepo()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var caller = FakeCurrentUser.SystemProtectedAdmin().WithId(CallerId);
        var provider = new SubscriptionDashboardProviderImpl(repo, caller);

        var kpis = await provider.GetKpisAsync(Array.Empty<Guid>(), CancellationToken.None);

        kpis.TotalMrrUsd.Should().Be(0m);
        kpis.TotalActiveSubscriptions.Should().Be(0);
        kpis.TrialSubscriptions.Should().Be(0);
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
        await repo
            .DidNotReceive()
            .GetActiveByTenantIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetKpisAsync_WithNullTenantIds_DeniesGlobalMrrToTenantlessNonPlatformCaller()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("dashboard.view");
        var provider = new SubscriptionDashboardProviderImpl(repo, caller);

        var kpis = await provider.GetKpisAsync(null, CancellationToken.None);

        kpis.TotalMrrUsd.Should().Be(0m);
        kpis.TotalActiveSubscriptions.Should().Be(0);
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetKpisAsync_WithNullTenantIds_ForTenantCaller_ScopesToCallerTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetActiveByTenantIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<TenantSubscription>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = TenantA,
                        Status = SubscriptionStatus.Active,
                        Type = SubscriptionType.Monthly,
                        TotalAmountUsd = 149m,
                    },
                }
            );

        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var provider = new SubscriptionDashboardProviderImpl(repo, caller);

        var kpis = await provider.GetKpisAsync(null, CancellationToken.None);

        kpis.TotalMrrUsd.Should().Be(149m);
        kpis.TotalActiveSubscriptions.Should().Be(1);
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
        await repo
            .Received(1)
            .GetActiveByTenantIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(TenantA)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetKpisAsync_WithNullTenantIds_ForDrilledInProtectedAdmin_ScopesToContextTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetActiveByTenantIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<TenantSubscription>());

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .WithPermissions(FakeCurrentUser.DrillDownPermission)
            .WithTenantContext(TenantB);

        var provider = new SubscriptionDashboardProviderImpl(repo, caller);
        await provider.GetKpisAsync(null, CancellationToken.None);

        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
        await repo
            .Received(1)
            .GetActiveByTenantIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(TenantB)),
                Arg.Any<CancellationToken>()
            );
    }
}
