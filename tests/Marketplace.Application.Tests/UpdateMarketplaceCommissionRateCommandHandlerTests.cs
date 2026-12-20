using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

public sealed class UpdateMarketplaceCommissionRateCommandHandlerTests
{
    private readonly IMarketplaceCommissionSettingsRepository _settingsRepo =
        Substitute.For<IMarketplaceCommissionSettingsRepository>();
    private readonly IMarketplaceUnitOfWork _unitOfWork = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILogger<UpdateMarketplaceCommissionRateCommandHandler> _logger =
        Substitute.For<ILogger<UpdateMarketplaceCommissionRateCommandHandler>>();
    private readonly UpdateMarketplaceCommissionRateCommandHandler _handler;

    public UpdateMarketplaceCommissionRateCommandHandlerTests()
    {
        _handler = new UpdateMarketplaceCommissionRateCommandHandler(
            _settingsRepo,
            _unitOfWork,
            _logger
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateExistingSingleton_WhenOneExists()
    {
        var settings = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
        };
        _settingsRepo.GetAsync(Arg.Any<CancellationToken>()).Returns(settings);

        var result = await _handler.Handle(
            new UpdateMarketplaceCommissionRateCommand(0.15m),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        settings.GlobalCommissionRate.Should().Be(0.15m);
        _settingsRepo.Received(1).Update(settings);
        await _settingsRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<MarketplaceCommissionSettings>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSelfHeal_WhenSingletonIsMissing()
    {
        _settingsRepo
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns((MarketplaceCommissionSettings?)null);

        var result = await _handler.Handle(
            new UpdateMarketplaceCommissionRateCommand(0.15m),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _settingsRepo
            .Received(1)
            .AddAsync(
                Arg.Is<MarketplaceCommissionSettings>(s =>
                    s.Id == MarketplaceCommissionSettings.SingletonId
                    && s.GlobalCommissionRate == 0.15m
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(0.51)]
    public async Task Handle_ShouldReturnValidationFailure_WhenRateIsOutOfRange(decimal rate)
    {
        var result = await _handler.Handle(
            new UpdateMarketplaceCommissionRateCommand(rate),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _settingsRepo.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Command_ShouldRequireMarketplaceEnabledFeature()
    {
        var command = new UpdateMarketplaceCommissionRateCommand(0.15m);

        command.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)command).RequiredFeatureName.Should().Be("Marketplace.Enabled");
        FeatureGatePolicyRegistry
            .IsExcluded(typeof(UpdateMarketplaceCommissionRateCommand))
            .Should()
            .BeFalse();
    }
}
