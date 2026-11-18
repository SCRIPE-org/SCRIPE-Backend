using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateMarketplaceCommissionRateCommand"/> -- wired with
/// <see cref="IBlanketRestrictedWrite"/>, not the precise per-property check, because
/// <see cref="UpdateMarketplaceCommissionRateCommand.Rate"/>'s own default value (<c>0m</c>) is
/// itself a real, deliberate commission rate, so "non-default means sent" cannot distinguish
/// intent for this field. See the command's own remarks and
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// Every test wires the REAL <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the REAL <see cref="UpdateMarketplaceCommissionRateCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran and the singleton's persisted rate genuinely never changed.
/// </summary>
public sealed class UpdateMarketplaceCommissionRateFieldRestrictionTests
{
    private readonly IMarketplaceCommissionSettingsRepository _settingsRepo =
        Substitute.For<IMarketplaceCommissionSettingsRepository>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILogger<UpdateMarketplaceCommissionRateCommandHandler> _logger =
        Substitute.For<ILogger<UpdateMarketplaceCommissionRateCommandHandler>>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateMarketplaceCommissionRateCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateMarketplaceCommissionRateCommand,
        Result
    > _behavior;

    public UpdateMarketplaceCommissionRateFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _handler = new UpdateMarketplaceCommissionRateCommandHandler(_settingsRepo, _uow, _logger);
        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateMarketplaceCommissionRateCommand,
            Result
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateMarketplaceCommissionRateCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForAppFinancialsResource()
    {
        var command = new UpdateMarketplaceCommissionRateCommand(0.15m);

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("appfinancials");
    }

    // (a) ANY field restricted on "appfinancials" -> Forbidden, singleton never touched. Blanket
    // means the specific restricted field doesn't even need to be "Rate" or "GlobalCommissionRate"
    // -- any restriction on the resolved resource refuses the whole write, and this also proves a
    // real rate value (not just a zero/default one) still gets rejected.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnAppFinancials_ReturnsForbidden_AndSettingsUntouched()
    {
        SetRestrictedFields("appfinancials", "StripeTransferId");
        var settings = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
        };
        _settingsRepo.GetAsync(Arg.Any<CancellationToken>()).Returns(settings);
        var command = new UpdateMarketplaceCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        settings.GlobalCommissionRate.Should().Be(0.20m);
        await _settingsRepo.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
        _settingsRepo.DidNotReceive().Update(Arg.Any<MarketplaceCommissionSettings>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a2) Blanket also rejects a deliberate 0% rate write while restricted -- proves the default-
    // value-collision reasoning for choosing Blanket over the precise check actually holds: even
    // though 0m is Rate's CLR default, this write is refused all the same because Blanket doesn't
    // look at the value at all, it looks only at whether the resource has any restriction.
    [Fact]
    public async Task Handle_ZeroRateRestricted_ReturnsForbidden_AndSettingsUntouched()
    {
        SetRestrictedFields("appfinancials", "StripeTransferId");
        var settings = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
        };
        _settingsRepo.GetAsync(Arg.Any<CancellationToken>()).Returns(settings);
        var command = new UpdateMarketplaceCommissionRateCommand(0m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        settings.GlobalCommissionRate.Should().Be(0.20m);
        _settingsRepo.DidNotReceive().Update(Arg.Any<MarketplaceCommissionSettings>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Nothing restricted on "appfinancials" -> unchanged behavior, update succeeds normally.
    [Fact]
    public async Task Handle_NothingRestricted_UpdatesRateSuccessfully()
    {
        SetRestrictedFields(
            "appfinancials" /* nothing restricted */
        );
        var settings = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
        };
        _settingsRepo.GetAsync(Arg.Any<CancellationToken>()).Returns(settings);
        var command = new UpdateMarketplaceCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        settings.GlobalCommissionRate.Should().Be(0.15m);
        _settingsRepo.Received(1).Update(settings);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictedOnUnrelatedResource_PassesThrough()
    {
        SetRestrictedFields("someotherresource", "StripeTransferId");
        SetRestrictedFields(
            "appfinancials" /* nothing restricted for the real resource key */
        );
        var settings = new MarketplaceCommissionSettings
        {
            Id = MarketplaceCommissionSettings.SingletonId,
            GlobalCommissionRate = 0.20m,
        };
        _settingsRepo.GetAsync(Arg.Any<CancellationToken>()).Returns(settings);
        var command = new UpdateMarketplaceCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        settings.GlobalCommissionRate.Should().Be(0.15m);
        _settingsRepo.Received(1).Update(settings);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
