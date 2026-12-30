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

using Entity = Contacts.Domain.Entities.PersonProfile;

public sealed class UpdatePersonProfileCommandHandlerTests
{
    private readonly IPersonProfileRepository _repository =
        Substitute.For<IPersonProfileRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePersonProfileCommandHandler _handler;

    public UpdatePersonProfileCommandHandlerTests()
    {
        _handler = new UpdatePersonProfileCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var contactId = Guid.NewGuid();
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            contactId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            ContactId = contactId,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = command.ContactId, Type = ContactType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.ContactId.Should().Be(contactId);
        existingEntity.FirstName.Should().Be(command.FirstName);
        existingEntity.LastName.Should().Be(command.LastName);
        existingEntity.DateOfBirth.HasValue.Should().Be(command.DateOfBirth.HasValue);
        if (command.DateOfBirth.HasValue)
        {
            existingEntity.DateOfBirth!.Value.Should().Be(command.DateOfBirth.Value);
        }
        existingEntity.IsMinor.Should().Be(command.IsMinor);
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsLegacyUpdateForCanonicalPersonWithoutChangingFullName()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            contactId,
            "Yusuf",
            "Karim",
            null,
            false
        );
        var existing = new Entity
        {
            Id = command.Id,
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "مريم",
            FirstName = "Mariam",
            LastName = "Legacy",
        };
        _repository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.FullName.Should().Be("مريم");
        existing.FirstName.Should().Be("Mariam");
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AllowsDemographicUpdateForCanonicalPersonWithoutLegacyNameFields()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            contactId,
            null,
            null,
            new DateTime(2010, 4, 3),
            true
        );
        var existing = new Entity
        {
            Id = command.Id,
            TenantId = tenantId,
            ContactId = contactId,
            FullName = "مريم",
            FirstName = null,
            LastName = null,
        };
        _repository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.FullName.Should().Be("مريم");
        existing.FirstName.Should().BeNull();
        existing.LastName.Should().BeNull();
        existing.DateOfBirth.HasValue.Should().Be(command.DateOfBirth.HasValue);
        if (command.DateOfBirth.HasValue)
        {
            existing.DateOfBirth!.Value.Should().Be(command.DateOfBirth.Value);
        }
        existing.IsMinor.Should().BeTrue();
        await _unitOfWork.Received(1).SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdatePersonProfileCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactDoesNotExist()
    {
        // Arrange -- recovery: ContactId was previously assigned with zero existence/tenant check.
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;
        var existingEntity = new Entity { Id = decryptedGuid };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenContactTypeIsNotPerson()
    {
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = command.ContactId, Type = ContactType.Organization });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReassignedContactAlreadyHasAnotherPersonRecord()
    {
        var tenantId = Guid.NewGuid();
        var command = new UpdatePersonProfileCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.ContactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = command.ContactId,
                    TenantId = tenantId,
                    Type = ContactType.Person,
                }
            );
        _repository
            .ContactIdExistsAsync(
                command.ContactId,
                tenantId,
                decryptedGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectContactIdReassignment()
    {
        var originalContactId = Guid.NewGuid();
        var otherContactId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var command = new UpdatePersonProfileCommand(
            childId,
            otherContactId,
            "Yusuf",
            "Karim",
            null,
            false
        );
        var existing = new Entity
        {
            Id = childId,
            ContactId = originalContactId,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(existing);
        _contactRepository
            .GetByIdAsync(otherContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = otherContactId, Type = ContactType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.ContactId.Should().Be(originalContactId);
        await _unitOfWork
            .DidNotReceive()
            .SaveContactUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
