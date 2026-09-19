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

using Entity = PartyKernel.Domain.Entities.PartyRelationship;

public sealed class UpdatePartyRelationshipCommandHandlerTests
{
    private readonly IPartyRelationshipRepository _repository = Substitute.For<IPartyRelationshipRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyRelationshipCommandHandler _handler;

    public UpdatePartyRelationshipCommandHandlerTests()
    {
        _handler = new UpdatePartyRelationshipCommandHandler(_repository, _partyRepository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldUpdateEntity_WhenItExists()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            SourcePartyId = Guid.NewGuid(),
            TargetPartyId = Guid.NewGuid(),
            RelationshipType = PartyRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow.AddMonths(-6),
            ValidTo = null
        };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newSource = Guid.NewGuid();
        var newTarget = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(1);
        _partyRepository.GetByIdAsync(newSource, Arg.Any<CancellationToken>())
            .Returns(new PartyKernel.Domain.Entities.Party { Id = newSource });
        _partyRepository.GetByIdAsync(newTarget, Arg.Any<CancellationToken>())
            .Returns(new PartyKernel.Domain.Entities.Party { Id = newTarget });
        var command = new UpdatePartyRelationshipCommand(
            "encrypted-id",
            newSource,
            newTarget,
            PartyRelationshipType.EmergencyContact,
            newValidFrom,
            newValidTo);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.SourcePartyId.Should().Be(newSource);
        existing.TargetPartyId.Should().Be(newTarget);
        existing.RelationshipType.Should().Be(PartyRelationshipType.EmergencyContact);
        existing.ValidFrom.Should().Be(newValidFrom);
        existing.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad-id").Returns(Guid.Empty);
        var command = new UpdatePartyRelationshipCommand(
            "bad-id",
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null);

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
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdatePartyRelationshipCommand(
            "encrypted-id",
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null);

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
        // Arrange -- recovery: SourcePartyId/TargetPartyId were previously assigned with
        // zero existence/tenant check.
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyRelationshipCommand(
            "encrypted-id", Guid.NewGuid(), Guid.NewGuid(), PartyRelationshipType.Guardian, DateTime.UtcNow, null);
        _partyRepository.GetByIdAsync(command.SourcePartyId, Arg.Any<CancellationToken>())
            .Returns((PartyKernel.Domain.Entities.Party?)null);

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
        var existing = new Entity { Id = id };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyRelationshipCommand(
            "encrypted-id", Guid.NewGuid(), Guid.NewGuid(), PartyRelationshipType.Guardian, DateTime.UtcNow, null);
        _partyRepository.GetByIdAsync(command.SourcePartyId, Arg.Any<CancellationToken>())
            .Returns(new PartyKernel.Domain.Entities.Party { Id = command.SourcePartyId });
        _partyRepository.GetByIdAsync(command.TargetPartyId, Arg.Any<CancellationToken>())
            .Returns((PartyKernel.Domain.Entities.Party?)null);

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
        var partyId = Guid.NewGuid();
        var existing = new Entity { Id = id };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        var command = new UpdatePartyRelationshipCommand(
            "encrypted-id", partyId, partyId, PartyRelationshipType.Guardian, DateTime.UtcNow, null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _partyRepository.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
