using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactRelationship;

public sealed class CreateContactRelationshipCommandHandlerTests
{
    private readonly IContactRelationshipRepository _repository =
        Substitute.For<IContactRelationshipRepository>();
    private readonly IContactRepository _partyRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateContactRelationshipCommandHandler _handler;

    public CreateContactRelationshipCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        _currentUser.TenantId.Returns(Guid.NewGuid());
        // Default: any queried party resolves as a valid, same-tenant party so existing
        // happy-path tests below (which use inline Guid.NewGuid() ids) keep passing.
        _partyRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Contact
            {
                Id = callInfo.Arg<Guid>(),
                TenantId = _currentUser.TenantId,
            });
        _handler = new CreateContactRelationshipCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnInternalId_WhenEntityIsCreatedSuccessfully()
    {
        Entity? captured = null;
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => captured = entity),
            Arg.Any<CancellationToken>()
        );
        var command = new CreateContactRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
        result.Value.Should().Be(captured!.Id);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var command = new CreateContactRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.EmergencyContact,
            DateTime.UtcNow,
            DateTime.UtcNow.AddYears(1)
        );
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenSourcePartyDoesNotExist()
    {
        // Recovery: SourceContactId/TargetContactId were previously assigned with
        // zero existence/tenant check.
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(sourceContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenSourcePartyBelongsToAnotherTenant()
    {
        // A cross-tenant source party is invisible to the tenant-scoped repository query, so
        // it surfaces identically to a nonexistent id: GetByIdAsync returns null. Target side
        // resolves via the constructor default (valid), proving source-side rejection is
        // independent of the target side.
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(sourceContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTargetPartyDoesNotExist()
    {
        // Source side resolves via the constructor default (valid), proving the rejection is
        // caused specifically by the target party check, independent of the source side.
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(targetContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTargetPartyBelongsToAnotherTenant()
    {
        // A cross-tenant target party is invisible to the tenant-scoped repository query, so
        // it surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(targetContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenSourceAndTargetAreTheSameParty()
    {
        // Gap: nothing previously stopped a party from being recorded in a relationship with
        // itself.
        var contactId = Guid.NewGuid();
        var command = new CreateContactRelationshipCommand(
            contactId,
            contactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext()
    {
        // P0 fix: a null TenantId (e.g. a platform Super Admin with no tenant context) must
        // never reach entity construction — BaseDbContext's global tenant query filter treats a
        // NULL TenantId row as visible to every tenant, turning a missing guard into a live
        // cross-tenant leak.
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new CreateContactRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserTenantIsEmpty()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var command = new CreateContactRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationSource()
    {
        var tenantId = _currentUser.TenantId;
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var sourceParty = new Contact
        {
            Id = sourceContactId,
            TenantId = tenantId,
            Type = ContactType.Organization,
        };
        var targetParty = new Contact
        {
            Id = targetContactId,
            TenantId = tenantId,
            Type = ContactType.Person,
        };
        _partyRepository
            .GetByIdAsync(sourceContactId, Arg.Any<CancellationToken>())
            .Returns(sourceParty);
        _partyRepository
            .GetByIdAsync(targetContactId, Arg.Any<CancellationToken>())
            .Returns(targetParty);

        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both parties to be of type Person");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationTarget()
    {
        var tenantId = _currentUser.TenantId;
        var sourceContactId = Guid.NewGuid();
        var targetContactId = Guid.NewGuid();
        var sourceParty = new Contact
        {
            Id = sourceContactId,
            TenantId = tenantId,
            Type = ContactType.Person,
        };
        var targetParty = new Contact
        {
            Id = targetContactId,
            TenantId = tenantId,
            Type = ContactType.Organization,
        };
        _partyRepository
            .GetByIdAsync(sourceContactId, Arg.Any<CancellationToken>())
            .Returns(sourceParty);
        _partyRepository
            .GetByIdAsync(targetContactId, Arg.Any<CancellationToken>())
            .Returns(targetParty);

        var command = new CreateContactRelationshipCommand(
            sourceContactId,
            targetContactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both parties to be of type Person");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
