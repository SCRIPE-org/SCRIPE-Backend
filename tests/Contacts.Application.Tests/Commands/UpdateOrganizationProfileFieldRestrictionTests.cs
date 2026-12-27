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

using Entity = Contacts.Domain.Entities.OrganizationProfile;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateOrganizationProfileCommand"/> ("organization-profiles" resource, restriction
/// candidates: <c>LegalName</c> and <c>TaxId</c> -- a tax/financial identifier), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateOrganizationProfileCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own infra dependencies are mocked, so a rejection here means the handler genuinely
/// never ran.
///
/// This is a full-replacement command, so any configured restriction for this resource blocks the
/// entire write. That protects nullable TaxId clears as well as default-valued fields.
/// </summary>
public sealed class UpdateOrganizationProfileFieldRestrictionTests
{
    private readonly IOrganizationProfileRepository _repository =
        Substitute.For<IOrganizationProfileRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateOrganizationProfileCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateOrganizationProfileCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();
    private const string OriginalLegalName = "Old Legal Name";
    private const string OriginalTaxId = "EG-0000000";

    public UpdateOrganizationProfileFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _entity = new Entity
        {
            Id = _id,
            ContactId = _contactId,
            LegalName = OriginalLegalName,
            TaxId = OriginalTaxId,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _contactId, Type = ContactType.Organization });

        _handler = new UpdateOrganizationProfileCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateOrganizationProfileCommand,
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

    private Task<Result> RunThroughBehavior(UpdateOrganizationProfileCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) LegalName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_LegalNameNotRestricted_RealValueSent_UpdatesLegalName()
    {
        SetRestrictedFields("organization-profiles"); // nothing restricted

        var command = new UpdateOrganizationProfileCommand(
            _id,
            _contactId,
            "New Legal Name",
            OriginalTaxId
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.LegalName.Should().Be("New Legal Name");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) LegalName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_LegalNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("organization-profiles", "LegalName");

        var command = new UpdateOrganizationProfileCommand(
            _id,
            _contactId,
            "Attacker LLC",
            OriginalTaxId
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker LLC");
        error.Message.Should().NotContain("LegalName");
        _entity.LegalName.Should().Be(OriginalLegalName);
        _entity.TaxId.Should().Be(OriginalTaxId);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) LegalName restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("person-profiles", not this handler's "organization-profiles") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_LegalNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("person-profiles", "LegalName");
        // "organization-profiles" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("organization-profiles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateOrganizationProfileCommand(
            _id,
            _contactId,
            "New Legal Name",
            OriginalTaxId
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.LegalName.Should().Be("New Legal Name");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // TaxId restricted, real (non-default) value sent -> Forbidden, entity left unchanged.
    // Same shape as (a) for the second restriction candidate.
    [Fact]
    public async Task Handle_TaxIdRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("organization-profiles", "TaxId");

        var command = new UpdateOrganizationProfileCommand(
            _id,
            _contactId,
            OriginalLegalName,
            "EG-9999999"
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.TaxId.Should().Be(OriginalTaxId);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // A restricted nullable TaxId sent as null must not be cleared through the CLR-default gap.
    [Fact]
    public async Task Handle_TaxIdRestricted_NullSent_ReturnsForbidden_AndLeavesTaxIdUnchanged()
    {
        SetRestrictedFields("organization-profiles", "TaxId");

        var command = new UpdateOrganizationProfileCommand(_id, _contactId, OriginalLegalName, null);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _entity.TaxId.Should().Be(OriginalTaxId);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
