using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.SetOverrideCost;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="SetOverrideCostCommand"/>'s <c>AmountUsd</c> is a decimal
/// financial figure where <c>0m</c> (its CLR default) is also a real, deliberately-sendable value
/// (a free-access override), so it implements <see cref="IBlanketRestrictedWrite"/> rather than
/// the precise per-property <see cref="IHasRestrictableFields"/> check -- see the command's own
/// remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="SetOverrideCostCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and the
/// stored cost adjustment genuinely never changed.
/// </summary>
public sealed class SetOverrideCostFieldRestrictionTests
{
    private readonly IOverrideCostRepository _costRepo = Substitute.For<IOverrideCostRepository>();
    private readonly IFeatureOverrideRepository _overrideRepo =
        Substitute.For<IFeatureOverrideRepository>();
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly ISubscriptionPricingService _pricingService =
        Substitute.For<ISubscriptionPricingService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly SetOverrideCostCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<SetOverrideCostCommand, Result> _behavior;
    private readonly OverrideCostAdjustment _adjustment;

    private static readonly Guid OverrideId = Guid.NewGuid();
    private const string EncodedOverrideId = "encrypted-override-id";
    private const decimal OriginalAmount = 25.00m;

    public SetOverrideCostFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedOverrideId).Returns(OverrideId);

        _adjustment = new OverrideCostAdjustment
        {
            Id = Guid.NewGuid(),
            OverrideId = OverrideId,
            AmountUsd = OriginalAmount,
            Reason = "Original reason",
        };
        _costRepo
            .GetByOverrideIdAsync(OverrideId, Arg.Any<CancellationToken>())
            .Returns(_adjustment);

        // No feature-override entity found by this ID -> pricing recalculation no-ops.
        _overrideRepo
            .GetByIdAsync(OverrideId, Arg.Any<CancellationToken>())
            .Returns((TenantFeatureOverride?)null);

        _handler = new SetOverrideCostCommandHandler(
            _costRepo,
            _overrideRepo,
            _subscriptionRepo,
            _pricingService,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<SetOverrideCostCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static SetOverrideCostCommand BuildCommand(decimal amountUsd) =>
        new(EncodedOverrideId, amountUsd, "New reason");

    private Task<Result> RunThroughBehavior(SetOverrideCostCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForTenantFeaturesResource()
    {
        var command = BuildCommand(50m);

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("tenantfeatures");
    }

    // (a) ANY field restricted on "tenantfeatures", real AmountUsd sent -> Forbidden, adjustment
    // unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnTenantFeatures_RealAmountSent_ReturnsForbidden_AndLeavesAmountUnchanged()
    {
        SetRestrictedFields("tenantfeatures", "SomeUnrelatedRestrictedField");

        var command = BuildCommand(50m);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _adjustment.AmountUsd.Should().Be(OriginalAmount);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Restricted + AmountUsd=0m ("free access", the exact default-collision this Blanket choice
    // protects against) -> STILL Forbidden. A precise per-property check would see 0m == default
    // and let this through as "not sent".
    [Fact]
    public async Task Handle_AnyFieldRestrictedOnTenantFeatures_AmountSetToZero_StillReturnsForbidden()
    {
        SetRestrictedFields("tenantfeatures", "SomeUnrelatedRestrictedField");

        var command = BuildCommand(0m);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _adjustment.AmountUsd.Should().Be(OriginalAmount);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) nothing restricted on "tenantfeatures" -> regression-safety passthrough, amount updates.
    [Fact]
    public async Task Handle_NothingRestrictedOnTenantFeatures_UpdatesAmount()
    {
        SetRestrictedFields("tenantfeatures"); // nothing restricted

        var command = BuildCommand(50m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _adjustment.AmountUsd.Should().Be(50m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectTenantFeaturesWrite()
    {
        SetRestrictedFields("subscriptions", "CustomRefundAmount");
        SetRestrictedFields("tenantfeatures"); // nothing restricted for this resource

        var command = BuildCommand(50m);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _adjustment.AmountUsd.Should().Be(50m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
