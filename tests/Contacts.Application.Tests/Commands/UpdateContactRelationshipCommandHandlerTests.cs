using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactRelationship;

public sealed class UpdatePartyRelationshipCommandHandlerTests
{
    private readonly IPartyRelationshipRepository _repository =
        Substitute.For<IPartyRelationshipRepository>();
    private readonly IContactRepository _partyRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdatePartyRelationshipCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdatePartyRelationshipCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdatePartyRelationshipCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateEntity_WhenItExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _tenantId,
            SourceContactId = Guid.NewGuid(),
            TargetContactId = Guid.NewGuid(),
            RelationshipType = PartyRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null,
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newSource = Guid.NewGuid();
        var newTarget = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(1);
        _partyRepository
            .GetByIdAsync(newSource, Arg.Any<CancellationToken>())
            .Returns(
                new Contacts.Domain.Entities.Contact { Id = newSource, TenantId = _tenantId }
            );
        _partyRepository
            .GetByIdAsync(newTarget, Arg.Any<CancellationToken>())
            .Returns(
                new Contacts.Domain.Entities.Contact { Id = newTarget, TenantId = _tenantId }
            );
        var command = new UpdatePartyRelationshipCommand(
            id,
            newSource,
            newTarget,
            PartyRelationshipType.EmergencyContact,
            newValidFrom,
            newValidTo
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.SourceContactId.Should().Be(newSource);
        existing.TargetContactId.Should().Be(newTarget);
        existing.RelationshipType.Should().Be(PartyRelationshipType.EmergencyContact);
        existing.ValidFrom.Should().Be(newValidFrom);
        existing.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange

        var command = new UpdatePartyRelationshipCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdatePartyRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenSourcePartyDoesNotExist()
    {
        // Arrange -- recovery: SourceContactId/TargetContactId were previously assigned with
        // zero existence/tenant check.
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(command.SourceContactId, Arg.Any<CancellationToken>())
            .Returns((Contacts.Domain.Entities.Contact?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTargetPartyDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(command.SourceContactId, Arg.Any<CancellationToken>())
            .Returns(new Contacts.Domain.Entities.Contact { Id = command.SourceContactId });
        _partyRepository
            .GetByIdAsync(command.TargetContactId, Arg.Any<CancellationToken>())
            .Returns((Contacts.Domain.Entities.Contact?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenSourceAndTargetAreTheSameParty()
    {
        // Gap: nothing previously stopped a party from being recorded in a relationship with
        // itself.
        var id = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        var command = new UpdatePartyRelationshipCommand(
            id,
            contactId,
            contactId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationParty()
    {
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var sourceParty = new Contacts.Domain.Entities.Contact
        {
            Id = sourceId,
            TenantId = _tenantId,
            Type = ContactType.Organization,
        };
        var targetParty = new Contacts.Domain.Entities.Contact
        {
            Id = targetId,
            TenantId = _tenantId,
            Type = ContactType.Person,
        };
        _partyRepository.GetByIdAsync(sourceId, Arg.Any<CancellationToken>()).Returns(sourceParty);
        _partyRepository.GetByIdAsync(targetId, Arg.Any<CancellationToken>()).Returns(targetParty);

        var command = new UpdatePartyRelationshipCommand(
            id,
            sourceId,
            targetId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both parties to be of type Person");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
