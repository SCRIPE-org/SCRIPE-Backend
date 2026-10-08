using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyPerson;

public sealed class UpdatePartyPersonCommandHandlerTests
{
    private readonly IPartyPersonRepository _repository = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyPersonCommandHandler _handler;

    public UpdatePartyPersonCommandHandlerTests()
    {
        _handler = new UpdatePartyPersonCommandHandler(_repository, _partyRepository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var partyId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand("encrypted-id", partyId, "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, PartyId = partyId, FirstName = "Omar", LastName = "Fahmy" };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PartyId, Type = PartyType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PartyId.Should().Be(partyId);
        existingEntity.FirstName.Should().Be(command.FirstName);
        existingEntity.LastName.Should().Be(command.LastName);
        existingEntity.DateOfBirth.Should().Be(command.DateOfBirth);
        existingEntity.IsMinor.Should().Be(command.IsMinor);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdatePartyPersonCommand("invalid-id", Guid.NewGuid(), "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdatePartyPersonCommand("encrypted-id", Guid.NewGuid(), "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Arrange -- recovery: PartyId was previously assigned with zero existence/tenant check.
        var command = new UpdatePartyPersonCommand("encrypted-id", Guid.NewGuid(), "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>()).Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPartyTypeIsNotPerson()
    {
        var command = new UpdatePartyPersonCommand("encrypted-id", Guid.NewGuid(), "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, FirstName = "Omar", LastName = "Fahmy" };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PartyId, Type = PartyType.Organization });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReassignedPartyAlreadyHasAnotherPersonRecord()
    {
        var command = new UpdatePartyPersonCommand("encrypted-id", Guid.NewGuid(), "Yusuf", "Karim", new DateTime(2010, 4, 3), true);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, FirstName = "Omar", LastName = "Fahmy" };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PartyId, Type = PartyType.Person });
        _repository.PartyIdExistsAsync(command.PartyId, decryptedGuid, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_ShouldRejectPartyIdReassignment()
    {
        var originalPartyId = Guid.NewGuid();
        var otherPartyId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var command = new UpdatePartyPersonCommand("encrypted-id", otherPartyId, "Yusuf", "Karim", null, false);
        var existing = new Entity { Id = childId, PartyId = originalPartyId, FirstName = "Omar", LastName = "Fahmy" };
        _idEncryption.TryDecrypt(command.Id).Returns(childId);
        _repository.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository.GetByIdAsync(otherPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = otherPartyId, Type = PartyType.Person });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.PartyId.Should().Be(originalPartyId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

}
