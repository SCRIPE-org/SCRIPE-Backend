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

using Entity = Contacts.Domain.Entities.Contact;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateContactCommand"/> ("contacts" resource, restriction candidate:
/// <c>DisplayName</c>), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateContactCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// <c>DisplayName</c> genuinely never changed. <c>LinkedUserId</c>/<c>LinkedCustomerAccountId</c> are left
/// null throughout so the cross-module adapter validation branches are not exercised -- they are
/// out of scope for this guard.
/// </summary>
public sealed class UpdateContactFieldRestrictionTests
{
    private readonly IContactRepository _repository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly IUserReader _adminReader = Substitute.For<IUserReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateContactCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateContactCommand, Result> _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string OriginalDisplayName = "Old Name";

    public UpdateContactFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _entity = new Entity
        {
            Id = _id,
            TenantId = _tenantId,
            Type = ContactType.Person,
            DisplayName = OriginalDisplayName,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateContactCommandHandler(
            _repository,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _localizer
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateContactCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateContactCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) DisplayName NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DisplayNameNotRestricted_RealValueSent_UpdatesDisplayName()
    {
        SetRestrictedFields("contacts"); // nothing restricted for "contacts"

        var command = new UpdateContactCommand(_id, ContactType.Person, "New Name", null, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DisplayName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_DisplayNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("contacts", "DisplayName");

        var command = new UpdateContactCommand(
            _id,
            ContactType.Person,
            "Attacker Name",
            null,
            null
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Name");
        error.Message.Should().NotContain("DisplayName");
        _entity.DisplayName.Should().Be(OriginalDisplayName);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) DisplayName restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("contactpoints", not this handler's "contacts") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DisplayNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("contactpoints", "DisplayName");
        // "contacts" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("contacts", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateContactCommand(_id, ContactType.Person, "New Name", null, null);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.DisplayName.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
