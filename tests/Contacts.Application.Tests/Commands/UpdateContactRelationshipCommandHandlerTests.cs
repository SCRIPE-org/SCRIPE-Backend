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

public sealed class UpdateContactRelationshipCommandHandlerTests
{
    private readonly IContactRelationshipRepository _repository =
        Substitute.For<IContactRelationshipRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateContactRelationshipCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateContactRelationshipCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdateContactRelationshipCommandHandler(
            _repository,
            _contactRepository,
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
            RelationshipType = ContactRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null,
        };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newSource = Guid.NewGuid();
        var newTarget = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(1);
        _contactRepository
            .GetByIdAsync(newSource, Arg.Any<CancellationToken>())
            .Returns(new Contacts.Domain.Entities.Contact { Id = newSource, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(newTarget, Arg.Any<CancellationToken>())
            .Returns(new Contacts.Domain.Entities.Contact { Id = newTarget, TenantId = _tenantId });
        var command = new UpdateContactRelationshipCommand(
            id,
            newSource,
            newTarget,
            ContactRelationshipType.EmergencyContact,
            newValidFrom,
            newValidTo
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.SourceContactId.Should().Be(newSource);
        existing.TargetContactId.Should().Be(newTarget);
        existing.RelationshipType.Should().Be(ContactRelationshipType.EmergencyContact);
        existing.ValidFrom.Should().Be(newValidFrom);
        existing.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange

        var command = new UpdateContactRelationshipCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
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
        var command = new UpdateContactRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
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
    public async Task Handle_ShouldReturnNotFound_WhenSourceContactDoesNotExist()
    {
        // Arrange -- recovery: SourceContactId/TargetContactId were previously assigned with
        // zero existence/tenant check.
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateContactRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _contactRepository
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
    public async Task Handle_ShouldReturnNotFound_WhenTargetContactDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateContactRelationshipCommand(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _contactRepository
            .GetByIdAsync(command.SourceContactId, Arg.Any<CancellationToken>())
            .Returns(new Contacts.Domain.Entities.Contact { Id = command.SourceContactId });
        _contactRepository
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
    public async Task Handle_ShouldReturnValidationError_WhenSourceAndTargetAreTheSameContact()
    {
        // Gap: nothing previously stopped a contact from being recorded in a relationship with
        // itself.
        var id = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };

        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        var command = new UpdateContactRelationshipCommand(
            id,
            contactId,
            contactId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationContact()
    {
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, TenantId = _tenantId };
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var sourceContact = new Contacts.Domain.Entities.Contact
        {
            Id = sourceId,
            TenantId = _tenantId,
            Type = ContactType.Organization,
        };
        var targetContact = new Contacts.Domain.Entities.Contact
        {
            Id = targetId,
            TenantId = _tenantId,
            Type = ContactType.Person,
        };
        _contactRepository.GetByIdAsync(sourceId, Arg.Any<CancellationToken>()).Returns(sourceContact);
        _contactRepository.GetByIdAsync(targetId, Arg.Any<CancellationToken>()).Returns(targetContact);

        var command = new UpdateContactRelationshipCommand(
            id,
            sourceId,
            targetId,
            ContactRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both contacts to be of type Person");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
