using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyPerson;

public sealed class UpdatePartyPersonCommandHandlerTests
{
    private readonly IPartyPersonRepository _repository = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyPersonCommandHandler _handler;

    public UpdatePartyPersonCommandHandlerTests()
    {
        _handler = new UpdatePartyPersonCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var partyId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand(
            Guid.NewGuid(),
            partyId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        var decryptedGuid = command.Id;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            PartyId = partyId,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PartyId, Type = PartyType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PartyId.Should().Be(partyId);
        existingEntity.FirstName.Should().Be(command.FirstName);
        existingEntity.LastName.Should().Be(command.LastName);
        existingEntity.DateOfBirth.HasValue.Should().Be(command.DateOfBirth.HasValue);
        if (command.DateOfBirth.HasValue)
        {
            existingEntity.DateOfBirth!.Value.Should().Be(command.DateOfBirth.Value);
        }
        existingEntity.IsMinor.Should().Be(command.IsMinor);
        await _unitOfWork.Received(1).SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsLegacyUpdateForCanonicalPersonWithoutChangingFullName()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand(
            Guid.NewGuid(),
            partyId,
            "Yusuf",
            "Karim",
            null,
            false
        );
        var existing = new Entity
        {
            Id = command.Id,
            TenantId = tenantId,
            PartyId = partyId,
            FullName = "مريم",
            FirstName = "Mariam",
            LastName = "Legacy",
        };
        _repository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.FullName.Should().Be("مريم");
        existing.FirstName.Should().Be("Mariam");
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AllowsDemographicUpdateForCanonicalPersonWithoutLegacyNameFields()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand(
            Guid.NewGuid(),
            partyId,
            null,
            null,
            new DateTime(2010, 4, 3),
            true
        );
        var existing = new Entity
        {
            Id = command.Id,
            TenantId = tenantId,
            PartyId = partyId,
            FullName = "مريم",
            FirstName = null,
            LastName = null,
        };
        _repository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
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
        await _unitOfWork.Received(1).SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdatePartyPersonCommand(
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
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdatePartyPersonCommand(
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
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Arrange -- recovery: PartyId was previously assigned with zero existence/tenant check.
        var command = new UpdatePartyPersonCommand(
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
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPartyTypeIsNotPerson()
    {
        var command = new UpdatePartyPersonCommand(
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
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PartyId, Type = PartyType.Organization });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReassignedPartyAlreadyHasAnotherPersonRecord()
    {
        var tenantId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand(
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
        _partyRepository
            .GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = command.PartyId,
                    TenantId = tenantId,
                    Type = PartyType.Person,
                }
            );
        _repository
            .PartyIdExistsAsync(
                command.PartyId,
                tenantId,
                decryptedGuid,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectPartyIdReassignment()
    {
        var originalPartyId = Guid.NewGuid();
        var otherPartyId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand(
            childId,
            otherPartyId,
            "Yusuf",
            "Karim",
            null,
            false
        );
        var existing = new Entity
        {
            Id = childId,
            PartyId = originalPartyId,
            FirstName = "Omar",
            LastName = "Fahmy",
        };

        _repository.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository
            .GetByIdAsync(otherPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = otherPartyId, Type = PartyType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.PartyId.Should().Be(originalPartyId);
        await _unitOfWork.DidNotReceive().SavePartyUpdateChangesAsync(Arg.Any<CancellationToken>());
    }
}
