using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Features.UpdateFeature;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;

namespace Entitlements.Application.Tests;

/// <summary>
/// FLS write-path Tier 2: <see cref="UpdateFeatureCommand"/> implements
/// <see cref="IHasRestrictableFields"/> for resource "features" -- candidates Description,
/// DisplayNameEn, DisplayNameAr. All three are nullable and assigned unconditionally by
/// <c>UpdateFeatureCommandHandler</c> (no <c>!= null</c> guard); omission-clears is an accepted,
/// documented limitation (see the command's own remarks), not a bug tested here.
///
/// Wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> in front
/// of the real <see cref="UpdateFeatureCommandHandler"/> -- only
/// <see cref="IRestrictedFieldsResolver"/> and the handler's own repository/unit-of-work
/// dependencies are mocked.
/// </summary>
public sealed class UpdateFeatureFieldRestrictionTests
{
    private readonly IFeatureRepository _repository = Substitute.For<IFeatureRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _resolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateFeatureCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateFeatureCommand, Result> _behavior;

    private static readonly Guid FeatureId = Guid.NewGuid();
    private const string EncodedFeatureId = "feature-id";
    private const string OriginalDisplayNameEn = "Original Display Name";

    private readonly Feature _feature;

    public UpdateFeatureFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _localizer
            .AlreadyExists(Arg.Any<string>())
            .Returns(ci => $"{ci.Arg<string>()} already exists");

        _idEncryption.TryDecrypt(EncodedFeatureId).Returns(FeatureId);

        _feature = new Feature
        {
            Id = FeatureId,
            Name = "Identity.MaxAdminsPerTenant",
            DisplayNameEn = OriginalDisplayNameEn,
            ValueType = FeatureValueType.Numeric,
            DefaultValue = "5",
            Module = "Identity",
            IsDeleted = false,
        };
        _repository.GetByIdAsync(FeatureId, Arg.Any<CancellationToken>()).Returns(_feature);
        _repository
            .NameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateFeatureCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateFeatureCommand, Result>(
            _resolver,
            _localizer
        );
    }

    private static UpdateFeatureCommand BuildCommand(string displayNameEn = "New Display Name") =>
        new(
            EncodedFeatureId,
            "Identity.MaxAdminsPerTenant",
            "Numeric",
            "5",
            "Identity",
            null,
            displayNameEn,
            null,
            null,
            0,
            false,
            true
        );

    private void SetRestrictedFields(params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _resolver
            .GetRestrictedFieldsAsync("features", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateFeatureCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Fact]
    public void Command_ImplementsHasRestrictableFields_ForFeaturesResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        ((IHasRestrictableFields)command).RestrictableResource.Should().Be("features");
    }

    // (b) DisplayNameEn NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DisplayNameEnNotRestricted_RealValueSent_UpdatesDisplayNameEn()
    {
        SetRestrictedFields(); // nothing restricted

        var command = BuildCommand("New Display Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _feature.DisplayNameEn.Should().Be("New Display Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayNameEn restricted, real value sent -> Forbidden, entity unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_RealValueSent_ReturnsForbidden_AndLeavesUnchanged()
    {
        SetRestrictedFields("DisplayNameEn");

        var command = BuildCommand("attacker-supplied-display-name");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker-supplied-display-name");
        error.Message.Should().NotContain("DisplayNameEn");
        _feature.DisplayNameEn.Should().Be(OriginalDisplayNameEn);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResource_DoesNotAffectFeaturesWrite()
    {
        _resolver
            .GetRestrictedFieldsAsync("editions", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new HashSet<string>(new[] { "DisplayNameEn" }, StringComparer.OrdinalIgnoreCase)
                )
            );
        SetRestrictedFields(); // nothing restricted for "features"

        var command = BuildCommand("New Display Name");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _feature.DisplayNameEn.Should().Be("New Display Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) DisplayNameEn restricted, request OMITS DisplayNameEn (sends null) -> passthrough --
    // proves the mechanism does not false-positive on ordinary omission.
    [Fact]
    public async Task Handle_DisplayNameEnRestricted_RequestOmitsDisplayNameEn_PassesThrough()
    {
        SetRestrictedFields("DisplayNameEn");

        var command = BuildCommand(displayNameEn: null!); // DisplayNameEn omitted (null)

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
