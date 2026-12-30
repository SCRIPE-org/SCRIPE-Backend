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

using Entity = Contacts.Domain.Entities.ContactRelationship;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateContactRelationshipCommand"/>'s <c>RelationshipType</c> field -- SCRIPE FLS
/// write-path Tier 2 rollout, Contacts module (see
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>).
///
/// Unlike a test that mocks <c>next</c> and never touches a real handler, every test here wires
/// the real behavior in front of the real <see cref="UpdateContactRelationshipCommandHandler.Handle"/>
/// as the pipeline's <c>next</c> delegate. Only <see cref="IRestrictedFieldsResolver"/> is mocked
/// beyond the handler's own infra dependencies -- so a rejection here means the handler genuinely
/// never ran and the entity's <c>RelationshipType</c> genuinely never changed, not merely that
/// some layer returned an error.
/// </summary>
public sealed class UpdateContactRelationshipFieldRestrictionTests
{
    private readonly IContactRelationshipRepository _repository =
        Substitute.For<IContactRelationshipRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateContactRelationshipCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateContactRelationshipCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _entityId = Guid.NewGuid();
    private readonly Guid _sourceContactId = Guid.NewGuid();
    private readonly Guid _targetContactId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateContactRelationshipFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        _entity = new Entity
        {
            Id = _entityId,
            TenantId = _tenantId,
            SourceContactId = _sourceContactId,
            TargetContactId = _targetContactId,
            RelationshipType = ContactRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null,
        };
        _repository.GetByIdAsync(_entityId, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_sourceContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _sourceContactId, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(_targetContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _targetContactId, TenantId = _tenantId });

        _handler = new UpdateContactRelationshipCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateContactRelationshipCommand,
            Result
        >(_restrictedFieldsResolver, _l);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private UpdateContactRelationshipCommand BuildCommand(
        ContactRelationshipType relationshipType
    ) => new(_entityId, _sourceContactId, _targetContactId, relationshipType, DateTime.UtcNow, null);

    private Task<Result> RunThroughBehavior(UpdateContactRelationshipCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (a) RelationshipType NOT restricted, real non-default value sent -> unchanged behavior,
    // update succeeds.
    [Fact]
    public async Task Handle_RelationshipTypeNotRestricted_RealValueSent_UpdatesEntity()
    {
        SetRestrictedFields("contact-relationships"); // nothing restricted for "contact-relationships"

        var command = BuildCommand(ContactRelationshipType.EmergencyContact);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RelationshipType.Should().Be(ContactRelationshipType.EmergencyContact);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) RelationshipType restricted, real non-default value sent -> Forbidden, entity left
    // unchanged, no save.
    [Fact]
    public async Task Handle_RelationshipTypeRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("contact-relationships", "RelationshipType");

        var command = BuildCommand(ContactRelationshipType.EmergencyContact);

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("RelationshipType");
        _entity.RelationshipType.Should().Be(ContactRelationshipType.Guardian);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) RelationshipType restricted, but keyed to a DIFFERENT resource than
    // "contact-relationships" -> passes through unaffected. Proves the resource-key scoping
    // actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_RelationshipTypeRestrictedForDifferentResource_PassesThroughUnaffected()
    {
        SetRestrictedFields("someotherresource", "RelationshipType");
        SetRestrictedFields("contact-relationships"); // nothing restricted for THIS resource

        var command = BuildCommand(ContactRelationshipType.EmergencyContact);

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.RelationshipType.Should().Be(ContactRelationshipType.EmergencyContact);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
