using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Marketplace.Application.Services;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Covers the 4-tier commission-rate resolution chain: per-developer override → per-edition
/// feature → platform global default → hardcoded fallback.
/// </summary>
public sealed class MarketplaceCommissionRateResolverTests
{
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IMarketplaceCommissionSettingsRepository _settingsRepo =
        Substitute.For<IMarketplaceCommissionSettingsRepository>();
    private readonly MarketplaceCommissionRateResolver _resolver;
    private readonly Guid _tenantId = Guid.NewGuid();

    public MarketplaceCommissionRateResolverTests()
    {
        _resolver = new MarketplaceCommissionRateResolver(_featureChecker, _settingsRepo);
    }

    [Fact]
    public async Task ResolveRateAsync_ShouldReturnDeveloperOverride_WhenSet_RegardlessOfEditionOrPlatformDefault()
    {
        _featureChecker
            .GetLimitAsync(
                _tenantId,
                "Marketplace.CommissionRatePercent",
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _settingsRepo
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns(new MarketplaceCommissionSettings { GlobalCommissionRate = 0.20m });

        var rate = await _resolver.ResolveRateAsync(
            _tenantId,
            developerOverride: 0.05m,
            CancellationToken.None
        );

        rate.Should().Be(0.05m);
    }

    [Fact]
    public async Task ResolveRateAsync_ShouldReturnEditionRate_WhenNoOverride_AndEditionSetsOne()
    {
        _featureChecker
            .GetLimitAsync(
                _tenantId,
                "Marketplace.CommissionRatePercent",
                Arg.Any<CancellationToken>()
            )
            .Returns(10);

        var rate = await _resolver.ResolveRateAsync(
            _tenantId,
            developerOverride: null,
            CancellationToken.None
        );

        rate.Should().Be(0.10m);
        await _settingsRepo.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveRateAsync_ShouldReturnPlatformDefault_WhenNoOverride_AndEditionDoesNotSetOne()
    {
        _featureChecker
            .GetLimitAsync(
                _tenantId,
                "Marketplace.CommissionRatePercent",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        _settingsRepo
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns(new MarketplaceCommissionSettings { GlobalCommissionRate = 0.20m });

        var rate = await _resolver.ResolveRateAsync(
            _tenantId,
            developerOverride: null,
            CancellationToken.None
        );

        rate.Should().Be(0.20m);
    }

    [Fact]
    public async Task ResolveRateAsync_ShouldReturnHardcodedFallback_WhenSettingsSingletonIsMissing()
    {
        _featureChecker
            .GetLimitAsync(
                _tenantId,
                "Marketplace.CommissionRatePercent",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        _settingsRepo
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns((MarketplaceCommissionSettings?)null);

        var rate = await _resolver.ResolveRateAsync(
            _tenantId,
            developerOverride: null,
            CancellationToken.None
        );

        rate.Should().Be(0.20m);
    }

    [Fact]
    public async Task ResolveRateAsync_ShouldClampEditionRate_ToValidPercentRange()
    {
        _featureChecker
            .GetLimitAsync(
                _tenantId,
                "Marketplace.CommissionRatePercent",
                Arg.Any<CancellationToken>()
            )
            .Returns(150);

        var rate = await _resolver.ResolveRateAsync(
            _tenantId,
            developerOverride: null,
            CancellationToken.None
        );

        rate.Should().Be(1.00m);
    }
}
