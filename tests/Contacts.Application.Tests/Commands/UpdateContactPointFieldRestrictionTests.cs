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

using Entity = Contacts.Domain.Entities.ContactPoint;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateContactPointCommand"/> and <see cref="CreateContactPointCommand"/>
/// ("contact-points" resource), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 1.
///
/// Update tests wire the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateContactPointCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate; only the resolver and handler infra dependencies are mocked. Create guard
/// tests exercise the behavior with stub delegates, proving rejection before handler dispatch.
/// </summary>
public sealed class UpdateContactPointFieldRestrictionTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly UpdateContactPointCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateContactPointCommand,
        Result
    > _behavior;
    private readonly Entity _entity;

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();
    private const string OriginalValue = "+20 100 234 5678";

    public UpdateContactPointFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _entity = new Entity
        {
            Id = _id,
            TenantId = tenantId,
            ContactId = _contactId,
            Type = ContactPointType.Phone,
            Value = OriginalValue,
            IsPrimary = true,
        };
        _repository.GetByIdAsync(_id, Arg.Any<CancellationToken>()).Returns(_entity);
        _contactRepository
            .GetByIdAsync(_contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = _contactId, TenantId = tenantId });

        _handler = new UpdateContactPointCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _localizer,
            _currentUser
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateContactPointCommand, Result>(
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

    private Task<Result> RunThroughBehavior(UpdateContactPointCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    // (b) Value NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_ValueNotRestricted_RealValueSent_UpdatesValue()
    {
        SetRestrictedFields("contact-points"); // nothing restricted for "contact-points"

        var command = new UpdateContactPointCommand(
            _id,
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Value.Should().Be("new@example.test");
        _entity.Type.Should().Be(ContactPointType.Email);
        _entity.IsPrimary.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Value restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_ValueRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("contact-points", "Value");

        var command = new UpdateContactPointCommand(
            _id,
            _contactId,
            ContactPointType.Email,
            "attacker@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker@example.test");
        error.Message.Should().NotContain("Value");
        _entity.Value.Should().Be(OriginalValue);
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TypeRestricted_DefaultEmailSent_ReturnsForbidden_WithoutSaving()
    {
        SetRestrictedFields("contact-points", "Type");

        var command = new UpdateContactPointCommand(
            _id,
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeFailure(ErrorCodes.FieldRestricted).Type.Should().Be(ErrorType.Forbidden);
        _entity.Type.Should().Be(ContactPointType.Phone);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IsPrimaryRestricted_DefaultFalseSent_ReturnsForbidden_WithoutSaving()
    {
        SetRestrictedFields("contact-points", "IsPrimary");

        var command = new UpdateContactPointCommand(
            _id,
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            false
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeFailure(ErrorCodes.FieldRestricted).Type.Should().Be(ErrorType.Forbidden);
        _entity.IsPrimary.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Value restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("contacts", not this handler's "contact-points") -> passes through unaffected, proving the
    // resource-key scoping actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_ValueRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("contacts", "Value");
        // "contact-points" itself has nothing restricted.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("contact-points", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = new UpdateContactPointCommand(
            _id,
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            true
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _entity.Value.Should().Be("new@example.test");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateContactPoint_ValueRestrictedForSeededResource_IsRejected()
    {
        SetRestrictedFields("contact-points", "Value");
        var behavior = new FieldRestrictionEnforcementBehavior<
            CreateContactPointCommand,
            Result<Guid>
        >(_restrictedFieldsResolver, _localizer);
        var command = new CreateContactPointCommand(
            _contactId,
            ContactPointType.Email,
            "restricted@example.test",
            true
        );
        var handlerCalled = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        handlerCalled.Should().BeFalse();
        result.Error.Message.Should().NotContain("restricted@example.test");
    }

    [Fact]
    public async Task CreateContactPoint_TypeRestricted_DefaultEmail_IsRejectedBeforeHandlerDispatch()
    {
        SetRestrictedFields("contact-points", "Type");
        var behavior = new FieldRestrictionEnforcementBehavior<
            CreateContactPointCommand,
            Result<Guid>
        >(_restrictedFieldsResolver, _localizer);
        var command = new CreateContactPointCommand(
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            true
        );
        var handlerCalled = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        result.ShouldBeFailure(ErrorCodes.FieldRestricted).Type.Should().Be(ErrorType.Forbidden);
        handlerCalled.Should().BeFalse();
    }

    [Fact]
    public async Task CreateContactPoint_IsPrimaryRestricted_DefaultFalse_IsRejectedBeforeHandlerDispatch()
    {
        SetRestrictedFields("contact-points", "IsPrimary");
        var behavior = new FieldRestrictionEnforcementBehavior<
            CreateContactPointCommand,
            Result<Guid>
        >(_restrictedFieldsResolver, _localizer);
        var command = new CreateContactPointCommand(
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            false
        );
        var handlerCalled = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        result.ShouldBeFailure(ErrorCodes.FieldRestricted).Type.Should().Be(ErrorType.Forbidden);
        handlerCalled.Should().BeFalse();
    }

    [Fact]
    public async Task CreateContactPoint_WithNoRestrictions_DispatchesHandler()
    {
        SetRestrictedFields("contact-points");
        var behavior = new FieldRestrictionEnforcementBehavior<
            CreateContactPointCommand,
            Result<Guid>
        >(_restrictedFieldsResolver, _localizer);
        var command = new CreateContactPointCommand(
            _contactId,
            ContactPointType.Email,
            "new@example.test",
            false
        );
        var handlerCalled = false;

        var result = await behavior.Handle(
            command,
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        result.ShouldBeSuccess();
        handlerCalled.Should().BeTrue();
    }
}
