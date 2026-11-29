using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateGlobalCommissionRateCommand"/>'s <c>Rate</c> is a
/// decimal where <c>0m</c> (its CLR default) is also a real, deliberately-sendable business value
/// on this platform-wide singleton, so it implements <see cref="IBlanketRestrictedWrite"/> rather
/// than the precise per-property <see cref="IHasRestrictableFields"/> check -- see the command's
/// own remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateGlobalCommissionRateCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// singleton's rate genuinely never changed.
/// </summary>
public sealed class UpdateGlobalCommissionRateFieldRestrictionTests
{
    private readonly IConnectPlatformSettingsRepository _settingsRepo =
        Substitute.For<IConnectPlatformSettingsRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateGlobalCommissionRateCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateGlobalCommissionRateCommand,
        Result
    > _behavior;
    private readonly ConnectPlatformSettings _settings;

    private const decimal OriginalRate = 0.10m;

    public UpdateGlobalCommissionRateFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        _settings = new ConnectPlatformSettings
        {
            Id = ConnectPlatformSettings.SingletonId,
            GlobalCommissionRate = OriginalRate,
            DefaultPayoutDelayDays = 7,
            ConnectEnabled = true,
        };
        _settingsRepo
            .GetAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ConnectPlatformSettings?>(_settings));

        _handler = new UpdateGlobalCommissionRateCommandHandler(
            _settingsRepo,
            _unitOfWork,
            _localizer,
            Substitute.For<ILogger<UpdateGlobalCommissionRateCommandHandler>>()
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateGlobalCommissionRateCommand,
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

    private Task<Result> RunThroughBehavior(UpdateGlobalCommissionRateCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForCommissionsResource()
    {
        var command = new UpdateGlobalCommissionRateCommand(0.15m);

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("commissions");
    }

    // (a) ANY field restricted on "commissions" -> Forbidden, singleton unchanged, no SaveChanges.
    // Blanket means the specific restricted field name is irrelevant -- there is no per-property
    // signal a generic check could inspect, and 0m can't be used as an "omitted" sentinel either.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnCommissions_ReturnsForbidden_AndLeavesRateUnchanged()
    {
        SetRestrictedFields("commissions", "SomeUnrelatedRestrictedField");

        var command = new UpdateGlobalCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _settings.GlobalCommissionRate.Should().Be(OriginalRate);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) nothing restricted on "commissions" -> regression-safety passthrough, rate updates.
    [Fact]
    public async Task Handle_NothingRestrictedOnCommissions_UpdatesRate()
    {
        SetRestrictedFields("commissions"); // nothing restricted

        var command = new UpdateGlobalCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _settings.GlobalCommissionRate.Should().Be(0.15m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough. The
    // behavior resolves restricted fields keyed strictly by "commissions"; a restriction on some
    // unrelated resource must not leak into this check.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectCommissionsWrite()
    {
        SetRestrictedFields("stripeconnect", "Rate");
        SetRestrictedFields("commissions"); // nothing restricted for this resource

        var command = new UpdateGlobalCommissionRateCommand(0.15m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _settings.GlobalCommissionRate.Should().Be(0.15m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
