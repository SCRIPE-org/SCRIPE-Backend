using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="SetFeatureOverrideCommand"/>'s <c>Value</c> is an opaque
/// string wrapper whose CLR default is <c>null</c> (not <c>""</c>) and is always required for a
/// "Set" write, so it implements the precise per-property <see cref="IHasRestrictableFields"/>
/// check rather than <see cref="IBlanketRestrictedWrite"/> -- see the command's own remarks.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="SetFeatureOverrideCommandHandler.Handle"/> (only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work/cache
/// dependencies are mocked), so a rejection here means the handler genuinely never ran and no
/// override was ever added.
/// </summary>
public sealed class SetFeatureOverrideFieldRestrictionTests
{
    private readonly IFeatureOverrideRepository _overrideRepo =
        Substitute.For<IFeatureOverrideRepository>();
    private readonly IFeatureRepository _featureRepo = Substitute.For<IFeatureRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IFeatureCache _featureCache = Substitute.For<IFeatureCache>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ISubscriptionRepository _subscriptionRepo =
        Substitute.For<ISubscriptionRepository>();
    private readonly ISubscriptionPricingService _pricingService =
        Substitute.For<ISubscriptionPricingService>();
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly SetFeatureOverrideCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        SetFeatureOverrideCommand,
        Result<string>
    > _behavior;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid FeatureId = Guid.NewGuid();
    private const string EncodedTenantId = "encrypted-tenant-id";
    private const string EncodedFeatureId = "encrypted-feature-id";

    public SetFeatureOverrideFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _idEncryption.TryDecrypt(EncodedTenantId).Returns(TenantId);
        _idEncryption.TryDecrypt(EncodedFeatureId).Returns(FeatureId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted:" + ci.Arg<Guid>());

        var feature = new Feature
        {
            Id = FeatureId,
            Name = "Chat.MaxAttachments",
            ValueType = FeatureValueType.Text,
            DefaultValue = "0",
            Module = "Chat",
            IsDeleted = false,
        };
        _featureRepo.GetByIdAsync(FeatureId, Arg.Any<CancellationToken>()).Returns(feature);

        // No existing override -> create path. No active subscription -> pricing recalc no-ops.
        _overrideRepo
            .GetByTenantAndFeatureAsync(TenantId, FeatureId, true, Arg.Any<CancellationToken>())
            .Returns((TenantFeatureOverride?)null);
        _subscriptionRepo
            .GetActiveBaseAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns((TenantSubscription?)null);

        _handler = new SetFeatureOverrideCommandHandler(
            _overrideRepo,
            _featureRepo,
            _idEncryption,
            _unitOfWork,
            _featureCache,
            _localizer,
            _subscriptionRepo,
            _pricingService,
            _mediator
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            SetFeatureOverrideCommand,
            Result<string>
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static SetFeatureOverrideCommand BuildCommand(
        string value = "csv",
        string? reason = "Sales deal #1"
    ) => new(EncodedTenantId, EncodedFeatureId, value, reason);

    private Task<Result<string>> RunThroughBehavior(SetFeatureOverrideCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForTenantFeaturesResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("tenantfeatures");
    }

    // (a) Value restricted, real value sent -> Forbidden, no override created, no SaveChanges.
    [Fact]
    public async Task Handle_ValueRestricted_RealValueSent_ReturnsForbidden_AndCreatesNoOverride()
    {
        SetRestrictedFields("tenantfeatures", "Value");

        var command = BuildCommand(value: "csv,pdf");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        await _overrideRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<TenantFeatureOverride>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Value NOT restricted -> unchanged behavior, override created and saved.
    [Fact]
    public async Task Handle_ValueNotRestricted_CreatesOverride()
    {
        SetRestrictedFields("tenantfeatures"); // nothing restricted

        var command = BuildCommand(value: "csv,pdf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _overrideRepo
            .Received(1)
            .AddAsync(
                Arg.Is<TenantFeatureOverride>(o =>
                    o.Value == "csv,pdf" && o.TenantId == TenantId && o.FeatureId == FeatureId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectTenantFeaturesWrite()
    {
        SetRestrictedFields("subscriptions", "CustomRefundAmount");
        SetRestrictedFields("tenantfeatures"); // nothing restricted for this resource

        var command = BuildCommand(value: "csv,pdf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Reason restricted, request OMITS Reason (sends null) -> passthrough, no rejection.
    // Proves the mechanism does not false-positive on ordinary omission of the nullable field.
    [Fact]
    public async Task Handle_ReasonRestricted_RequestOmitsReason_PassesThrough_AndCreatesOverride()
    {
        SetRestrictedFields("tenantfeatures", "Reason");

        var command = BuildCommand(value: "csv,pdf", reason: null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _overrideRepo
            .Received(1)
            .AddAsync(
                Arg.Is<TenantFeatureOverride>(o => o.Reason == null && o.Value == "csv,pdf"),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Reason restricted, real Reason sent -> Forbidden, independently of Value's own guard.
    [Fact]
    public async Task Handle_ReasonRestricted_RealReasonSent_ReturnsForbidden_AndCreatesNoOverride()
    {
        SetRestrictedFields("tenantfeatures", "Reason");

        var command = BuildCommand(value: "csv,pdf", reason: "Sales deal #1234");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        await _overrideRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<TenantFeatureOverride>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
