using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using TestCommon.Helpers;
using Xunit;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyPerson;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePartyPersonCommand"/> ("party-people" resource, restriction candidates:
/// <c>FirstName</c>, <c>LastName</c>, <c>DateOfBirth</c>, <c>IsMinor</c> -- youth-data/
/// child-safety-adjacent fields, the highest individual sensitivity in
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1).
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdatePartyPersonCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran.
///
/// Two tests document known, accepted limitations recorded on
/// <see cref="UpdatePartyPersonCommand.RestrictableResource"/> rather than asserting they should
/// be fixed here: <see cref="Handle_DateOfBirthRestricted_NullSent_PassesThrough_ButClearsDateOfBirth"/>
/// (nullable field assigned unconditionally -- null is indistinguishable from "not sent") and
/// <see cref="Handle_IsMinorRestricted_FalseSent_PassesThrough_ButClearsIsMinorFlag"/> (non-nullable
/// bool restricted field -- its own CLR default, <c>false</c>, is indistinguishable from "not
/// sent", the general gap <c>FieldRestrictionEnforcementBehavior</c> documents for any restricted
/// bool).
/// </summary>
public sealed class UpdatePartyPersonFieldRestrictionTests
{
    private readonly IPartyPersonRepository _repository = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePartyPersonCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdatePartyPersonCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private const string EncryptedId = "enc-partyperson-id";
    private const string OriginalFirstName = "Omar";
    private const string OriginalLastName = "Fahmy";
    private static readonly DateTime OriginalDateOfBirth = new(2010, 4, 3);
    private const bool OriginalIsMinor = false;

    public UpdatePartyPersonFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_id);

        _entity = new Entity
        {
            Id = _id,
            PartyId = _partyId,
            FirstName = OriginalFirstName,
            LastName = OriginalLastName,
            DateOfBirth = OriginalDateOfBirth,
            IsMinor = OriginalIsMinor,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _partyRepository
            .GetByIdAsync(_partyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = _partyId, Type = PartyType.Person });

        _handler = new UpdatePartyPersonCommandHandler(
            _repository,
            _partyRepository,
            _idEncryption,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePartyPersonCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdatePartyPersonCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private UpdatePartyPersonCommand BaselineCommand(
        string? firstName = null,
        string? lastName = null,
        DateTime? dateOfBirth = null,
        bool? isMinor = null
    ) =>
        new(
            EncryptedId,
            _partyId,
            firstName ?? OriginalFirstName,
            lastName ?? OriginalLastName,
            dateOfBirth ?? OriginalDateOfBirth,
            isMinor ?? OriginalIsMinor
        );

    // (b) FirstName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_FirstNameNotRestricted_RealValueSent_UpdatesFirstName()
    {
        SetRestrictedFields("party-people"); // no fields are restricted for the canonical resource

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.FirstName.Should().Be("Yusuf");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) FirstName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_FirstNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("party-people", "FirstName");

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Yusuf");
        error.Message.Should().NotContain("FirstName");
        _entity.FirstName.Should().Be(OriginalFirstName);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) FirstName restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("party-organizations", not this handler's "party-people") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_FirstNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("party-organizations", "FirstName");
        // "party-people" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("party-people", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.FirstName.Should().Be("Yusuf");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // LastName restricted, real value sent -> Forbidden, entity left unchanged. Same shape as
    // (a) for the second string restriction candidate.
    [Fact]
    public async Task Handle_LastNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("party-people", "LastName");

        var command = BaselineCommand(lastName: "Attacker");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.LastName.Should().Be(OriginalLastName);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // DateOfBirth restricted, real (non-default) value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_DateOfBirthRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("party-people", "DateOfBirth");

        var command = BaselineCommand(dateOfBirth: new DateTime(1990, 1, 1));

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.DateOfBirth.Should().Be(OriginalDateOfBirth);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Known, accepted limitation (documented on RestrictableResource): DateOfBirth is nullable
    // and the handler assigns it unconditionally, so an explicit null is indistinguishable from
    // "not sent" -- the behavior does not block it, and the handler then clears DateOfBirth to
    // null. This test documents the gap; it is not asserting the gap should be closed here.
    [Fact]
    public async Task Handle_DateOfBirthRestricted_NullSent_PassesThrough_ButClearsDateOfBirth()
    {
        SetRestrictedFields("party-people", "DateOfBirth");

        // Constructed directly (not via BaselineCommand) -- BaselineCommand's `??` substitution
        // cannot express "explicitly send null" for a nullable optional parameter, since null
        // there means "use the original value".
        var command = new UpdatePartyPersonCommand(
            EncryptedId,
            _partyId,
            OriginalFirstName,
            OriginalLastName,
            null,
            OriginalIsMinor
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DateOfBirth.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // IsMinor restricted, true (non-default) sent -> Forbidden, entity left unchanged. IsMinor
    // is a protected-attribute flag, not a lifecycle toggle -- it gets the same coverage as any
    // other restricted field.
    [Fact]
    public async Task Handle_IsMinorRestricted_TrueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("party-people", "IsMinor");

        var command = BaselineCommand(isMinor: true);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.IsMinor.Should().Be(OriginalIsMinor);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Known, accepted limitation (documented on RestrictableResource): IsMinor is a
    // non-nullable bool, so its own CLR default (false) is indistinguishable from "not sent" --
    // a restricted caller sending false is not blocked, and the handler assigns it, flipping a
    // currently-true flag to false. This mirrors the general bool gap
    // FieldRestrictionEnforcementBehavior already documents; this test documents it landing on
    // this specific, sensitive flag. Not asserting the gap should be closed here.
    [Fact]
    public async Task Handle_IsMinorRestricted_FalseSent_PassesThrough_ButClearsIsMinorFlag()
    {
        _entity.IsMinor = true; // currently flagged as a minor
        SetRestrictedFields("party-people", "IsMinor");

        var command = BaselineCommand(isMinor: false);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.IsMinor.Should().BeFalse();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
