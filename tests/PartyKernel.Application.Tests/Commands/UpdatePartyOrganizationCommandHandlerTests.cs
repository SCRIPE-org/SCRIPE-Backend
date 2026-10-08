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

using Entity = PartyKernel.Domain.Entities.PartyOrganization;

public sealed class UpdatePartyOrganizationCommandHandlerTests
{
    private readonly IPartyOrganizationRepository _repository = Substitute.For<IPartyOrganizationRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyOrganizationCommandHandler _handler;

    public UpdatePartyOrganizationCommandHandlerTests()
    {
        _handler = new UpdatePartyOrganizationCommandHandler(_repository, _partyRepository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldUpdateEntity_WhenItExists()
    {
        var id = Guid.NewGuid();
        var existingPartyId = Guid.NewGuid();
        var existing = new Entity { Id = id, PartyId = existingPartyId, LegalName = "Old Legal Name", TaxId = "EG-0000000" };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = existingPartyId;
        _partyRepository.GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = newPartyId, Type = PartyType.Organization });
        var command = new UpdatePartyOrganizationCommand("encrypted-id", newPartyId, "Sahara Sports Complex LLC", "EG-4471928");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.PartyId.Should().Be(existingPartyId);
        existing.LegalName.Should().Be("Sahara Sports Complex LLC");
        existing.TaxId.Should().Be("EG-4471928");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        _idEncryption.TryDecrypt("bad-id").Returns(Guid.Empty);
        var command = new UpdatePartyOrganizationCommand("bad-id", Guid.NewGuid(), "Sahara Sports Complex LLC", "EG-4471928");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        var command = new UpdatePartyOrganizationCommand("encrypted-id", Guid.NewGuid(), "Sahara Sports Complex LLC", "EG-4471928");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Arrange -- recovery: PartyId was previously assigned with zero existence/tenant check.
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdatePartyOrganizationCommand("encrypted-id", Guid.NewGuid(), "Sahara Sports Complex LLC", "EG-4471928");
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>()).Returns((Party?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPartyTypeIsNotOrganization()
    {
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, PartyId = Guid.NewGuid(), LegalName = "Old Legal Name" };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = Guid.NewGuid();
        _partyRepository.GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = newPartyId, Type = PartyType.Person });
        var command = new UpdatePartyOrganizationCommand("encrypted-id", newPartyId, "Sahara Sports Complex LLC", "EG-4471928");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReassignedPartyAlreadyHasAnotherOrganizationRecord()
    {
        var id = Guid.NewGuid();
        var existing = new Entity { Id = id, PartyId = Guid.NewGuid(), LegalName = "Old Legal Name" };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var newPartyId = Guid.NewGuid();
        _partyRepository.GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = newPartyId, Type = PartyType.Organization });
        _repository.PartyIdExistsAsync(newPartyId, id, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");
        var command = new UpdatePartyOrganizationCommand("encrypted-id", newPartyId, "Sahara Sports Complex LLC", "EG-4471928");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_ShouldRejectPartyIdReassignment()
    {
        var childId = Guid.NewGuid();
        var originalPartyId = Guid.NewGuid();
        var otherPartyId = Guid.NewGuid();
        var existing = new Entity { Id = childId, PartyId = originalPartyId, LegalName = "Original LLC" };
        _idEncryption.TryDecrypt("encrypted-id").Returns(childId);
        _repository.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(existing);
        _partyRepository.GetByIdAsync(otherPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = otherPartyId, Type = PartyType.Organization });

        var result = await _handler.Handle(
            new UpdatePartyOrganizationCommand("encrypted-id", otherPartyId, "Changed LLC", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        existing.PartyId.Should().Be(originalPartyId);
        existing.LegalName.Should().Be("Original LLC");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

}
