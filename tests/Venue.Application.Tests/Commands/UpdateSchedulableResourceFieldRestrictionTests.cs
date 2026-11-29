using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateSchedulableResourceCommand"/> ("schedulableresources" resource, restriction
/// candidates UnitCount/MaxConcurrentUsage/Description/NamedUnitLabel -- <c>Description</c>
/// stands in as the representative property under test, same pattern as prior multi-candidate
/// waves e.g. <c>UpdateFeatureFieldRestrictionTests</c>) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateSchedulableResourceCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran and the entity's <c>Description</c> genuinely never changed.
///
/// No omission-passthrough case: <see cref="UpdateSchedulableResourceCommandHandler"/>
/// unconditionally assigns <c>Description</c>/<c>NamedUnitLabel</c> (no <c>!= null</c> guard),
/// so it is not patch-safe for those fields -- documented as the accepted limitation on
/// <see cref="UpdateSchedulableResourceCommand.RestrictableResource"/>, alongside the separate
/// <c>UnitCount</c> force-zero-on-composite limitation.
/// </summary>
public sealed class UpdateSchedulableResourceFieldRestrictionTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateSchedulableResourceCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateSchedulableResourceCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private const string EncryptedId = "encrypted-resource-id";
    private const string OriginalDescription = "Original description";

    public UpdateSchedulableResourceFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            Name = "Old Name",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _repository
            .NameExistsAsync(Arg.Any<string>(), _id, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateSchedulableResourceCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            VenueOperationalScopeGuardTestDouble.Allow()
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateSchedulableResourceCommand,
            Result
        >(_restrictedFieldsResolver, _localizer);
    }

    private static UpdateSchedulableResourceCommand LeafCommand(string? description) =>
        new(
            EncryptedId,
            "New Name",
            description,
            null,
            false,
            "Court",
            1,
            ResourceAllocationMode.SingleUnit,
            1
        );

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateSchedulableResourceCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("schedulableresources"); // nothing restricted

        var command = LeafCommand("New description");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real (non-default) value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("schedulableresources", "Description");

        var command = LeafCommand("Attacker description");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Description");
        error.Message.Should().NotContain("Attacker description");
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Name.Should().Be("Old Name");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Description restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("facilityresourceprofiles", not this handler's "schedulableresources") ->
    // passes through unaffected, proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("facilityresourceprofiles", "Description");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("schedulableresources", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = LeafCommand("New description");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
