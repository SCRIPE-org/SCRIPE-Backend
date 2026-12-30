using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.PersonProfile;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdatePersonProfileCommand"/> ("person-profiles" resource, restriction candidates:
/// <c>FirstName</c>, <c>LastName</c>, <c>DateOfBirth</c>, <c>IsMinor</c> -- youth-data/
/// child-safety-adjacent fields, the highest individual sensitivity in
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1).
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdatePersonProfileCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran.
///
/// This command is a full replacement, so any field-level restriction blocks the entire update.
/// This also protects meaningful null/false writes that cannot be distinguished from CLR defaults.
/// </summary>
public sealed class UpdatePersonProfileFieldRestrictionTests
{
    private readonly IPersonProfileRepository _repository =
        Substitute.For<IPersonProfileRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdatePersonProfileCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdatePersonProfileCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();
    private const string OriginalFirstName = "Omar";
    private const string OriginalLastName = "Fahmy";
    private static readonly DateTime OriginalDateOfBirth = new(2010, 4, 3);
    private const bool OriginalIsMinor = false;

    public UpdatePersonProfileFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _entity = new Entity
        {
            Id = _id,
            ContactId = _contactId,
            FirstName = OriginalFirstName,
            LastName = OriginalLastName,
            DateOfBirth = OriginalDateOfBirth,
            IsMinor = OriginalIsMinor,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _contactId, Type = ContactType.Person });

        _handler = new UpdatePersonProfileCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdatePersonProfileCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdatePersonProfileCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private UpdatePersonProfileCommand BaselineCommand(
        string? firstName = null,
        string? lastName = null,
        DateTime? dateOfBirth = null,
        bool? isMinor = null
    ) =>
        new(
            _id,
            _contactId,
            firstName ?? OriginalFirstName,
            lastName ?? OriginalLastName,
            dateOfBirth ?? OriginalDateOfBirth,
            isMinor ?? OriginalIsMinor
        );

    // (b) FirstName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_FirstNameNotRestricted_RealValueSent_UpdatesFirstName()
    {
        SetRestrictedFields("person-profiles"); // no fields are restricted for the canonical resource

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.FirstName.Should().Be("Yusuf");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) FirstName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_FirstNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("person-profiles", "FirstName");

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Yusuf");
        error.Message.Should().NotContain("FirstName");
        _entity.FirstName.Should().Be(OriginalFirstName);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) FirstName restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("organization-profiles", not this handler's "person-profiles") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_FirstNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("organization-profiles", "FirstName");
        // "person-profiles" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = BaselineCommand(firstName: "Yusuf");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.FirstName.Should().Be("Yusuf");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // LastName restricted, real value sent -> Forbidden, entity left unchanged. Same shape as
    // (a) for the second string restriction candidate.
    [Fact]
    public async Task Handle_LastNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("person-profiles", "LastName");

        var command = BaselineCommand(lastName: "Attacker");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.LastName.Should().Be(OriginalLastName);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // DateOfBirth restricted, real (non-default) value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_DateOfBirthRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("person-profiles", "DateOfBirth");

        var command = BaselineCommand(dateOfBirth: new DateTime(1990, 1, 1));

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.DateOfBirth.Should().Be(OriginalDateOfBirth);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // A restricted nullable field sent as null must not be cleared through the CLR-default gap.
    [Fact]
    public async Task Handle_DateOfBirthRestricted_NullSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("person-profiles", "DateOfBirth");

        // Constructed directly (not via BaselineCommand) -- BaselineCommand's `??` substitution
        // cannot express "explicitly send null" for a nullable optional parameter, since null
        // there means "use the original value".
        var command = new UpdatePersonProfileCommand(
            _id,
            _contactId,
            OriginalFirstName,
            OriginalLastName,
            null,
            OriginalIsMinor
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.DateOfBirth.Should().Be(OriginalDateOfBirth);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // IsMinor restricted, true (non-default) sent -> Forbidden, entity left unchanged. IsMinor
    // is a protected-attribute flag, not a lifecycle toggle -- it gets the same coverage as any
    // other restricted field.
    [Fact]
    public async Task Handle_IsMinorRestricted_TrueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("person-profiles", "IsMinor");

        var command = BaselineCommand(isMinor: true);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.IsMinor.Should().Be(OriginalIsMinor);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // A restricted bool sent as its CLR default must not clear the protected flag.
    [Fact]
    public async Task Handle_IsMinorRestricted_FalseSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        _entity.IsMinor = true; // currently flagged as a minor
        SetRestrictedFields("person-profiles", "IsMinor");

        var command = BaselineCommand(isMinor: false);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.IsMinor.Should().BeTrue();
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
