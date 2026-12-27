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

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactRole;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateContactRoleCommand"/> -- SCRIPE FLS write-path Tier 2 rollout, Contacts
/// module (see <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>).
///
/// No live PII/financial restriction candidate is identified for "contact-roles" today; these
/// tests use <c>RoleType</c> as the restricted-field stand-in per the rollout plan's instruction
/// that the mechanism is generic per-property-name and does not require a curated sensitivity
/// list to be exercised.
///
/// Every test here wires the real behavior in front of the real
/// <see cref="UpdateContactRoleCommandHandler.Handle"/> as the pipeline's <c>next</c> delegate.
/// Only <see cref="IRestrictedFieldsResolver"/> is mocked beyond the handler's own infra
/// dependencies -- so a rejection here means the handler genuinely never ran and the entity's
/// <c>RoleType</c> genuinely never changed, not merely that some layer returned an error.
/// </summary>
public sealed class UpdateContactRoleFieldRestrictionTests
{
    private readonly IContactRoleRepository _repository = Substitute.For<IContactRoleRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateContactRoleCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateContactRoleCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _entityId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateContactRoleFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        _entity = new Entity
        {
            Id = _entityId,
            ContactId = _contactId,
            RoleType = ContactRoleType.Customer,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null,
        };
        _repository.GetByIdAsync(_entityId, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _contactId, TenantId = _tenantId });
        _entity.TenantId = _tenantId;

        _handler = new UpdateContactRoleCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateContactRoleCommand, Result>(
            _restrictedFieldsResolver,
            _l
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private UpdateContactRoleCommand BuildCommand(ContactRoleType roleType) =>
        new(_entityId, _contactId, roleType, DateTime.UtcNow, null);

    private Task<Result> RunThroughBehavior(UpdateContactRoleCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) RoleType NOT restricted, real non-default value sent -> unchanged behavior, update
    // succeeds.
    [Fact]
    public async Task Handle_RoleTypeNotRestricted_RealValueSent_UpdatesEntity()
    {
        SetRestrictedFields("contact-roles"); // nothing restricted for "contact-roles"

        var command = BuildCommand(ContactRoleType.Booker);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RoleType.Should().Be(ContactRoleType.Booker);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) RoleType restricted, real non-default value sent -> Forbidden, entity left unchanged,
    // no save.
    [Fact]
    public async Task Handle_RoleTypeRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("contact-roles", "RoleType");

        var command = BuildCommand(ContactRoleType.Booker);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("RoleType");
        _entity.RoleType.Should().Be(ContactRoleType.Customer);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) RoleType restricted, but keyed to a DIFFERENT resource than "contact-roles" -> passes
    // through unaffected. Proves the resource-key scoping actually matters, not just "any
    // restriction blocks everything".
    [Fact]
    public async Task Handle_RoleTypeRestrictedForDifferentResource_PassesThroughUnaffected()
    {
        SetRestrictedFields("someotherresource", "RoleType");
        SetRestrictedFields("contact-roles"); // nothing restricted for THIS resource

        var command = BuildCommand(ContactRoleType.Booker);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RoleType.Should().Be(ContactRoleType.Booker);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
