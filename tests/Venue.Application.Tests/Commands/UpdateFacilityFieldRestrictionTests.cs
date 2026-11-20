using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Commands;

using Entity = Venue.Domain.Entities.Facility;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateFacilityCommand"/> ("facilities" resource) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 3.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateFacilityCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// the entity's <c>Description</c> genuinely never changed.
///
/// No omission-passthrough case: <see cref="UpdateFacilityCommandHandler"/> unconditionally
/// assigns <c>Description</c> (no <c>!= null</c> guard), so it is not patch-safe -- documented as
/// the accepted limitation on <see cref="UpdateFacilityCommand.RestrictableResource"/>.
/// </summary>
public sealed class UpdateFacilityFieldRestrictionTests
{
    private readonly IFacilityRepository _repository = Substitute.For<IFacilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateFacilityCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateFacilityCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _venueProfileId = Guid.NewGuid();
    private const string EncryptedId = "encrypted-facility-id";
    private const string OriginalDescription = "Original description";

    public UpdateFacilityFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            VenueProfileId = _venueProfileId,
            Code = "BLD-A",
            Name = "Old Name",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _repository
            .CodeExistsAsync(_venueProfileId, Arg.Any<string>(), _id, Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new UpdateFacilityCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _localizer,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateFacilityCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateFacilityCommand command)
    {
        command.RowVersion ??= _entity.RowVersion;
        return _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );
    }

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        SetRestrictedFields("facilities"); // nothing restricted for "facilities"

        var command = new UpdateFacilityCommand(
            EncryptedId,
            "BLD-A",
            "New Name",
            "New description"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Description restricted, real (non-default) value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("facilities", "Description");

        var command = new UpdateFacilityCommand(
            EncryptedId,
            "BLD-A",
            "New Name",
            "Attacker description"
        );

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
    // resource ("venueprofiles", not this handler's "facilities") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DescriptionRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("venueprofiles", "Description");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("facilities", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateFacilityCommand(
            EncryptedId,
            "BLD-A",
            "New Name",
            "New description"
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
