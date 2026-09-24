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

using Entity = PartyKernel.Domain.Entities.PartyRole;

public sealed class UpdatePartyRoleCommandHandlerTests
{
    private readonly IPartyRoleRepository _repository = Substitute.For<IPartyRoleRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdatePartyRoleCommandHandler _handler;

    public UpdatePartyRoleCommandHandlerTests()
    {
        _handler = new UpdatePartyRoleCommandHandler(_repository, _partyRepository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var decryptedGuid = Guid.NewGuid();
        var newPartyId = Guid.NewGuid();
        var newValidFrom = DateTime.UtcNow;
        var newValidTo = DateTime.UtcNow.AddYears(2);
        var command = new UpdatePartyRoleCommand("encrypted-id", newPartyId, PartyRoleType.Vendor, newValidFrom, newValidTo);
        var existingEntity = new Entity { Id = decryptedGuid, PartyId = Guid.NewGuid(), RoleType = PartyRoleType.Customer, ValidFrom = DateTime.UtcNow.AddYears(-1), ValidTo = null };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(newPartyId, Arg.Any<CancellationToken>())
            .Returns(new PartyKernel.Domain.Entities.Party { Id = newPartyId });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PartyId.Should().Be(newPartyId);
        existingEntity.RoleType.Should().Be(PartyRoleType.Vendor);
        existingEntity.ValidFrom.Should().Be(newValidFrom);
        existingEntity.ValidTo.Should().Be(newValidTo);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdatePartyRoleCommand("invalid-id", Guid.NewGuid(), PartyRoleType.Booker, DateTime.UtcNow, null);
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdatePartyRoleCommand("encrypted-id", Guid.NewGuid(), PartyRoleType.Partner, DateTime.UtcNow, null);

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
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdatePartyRoleCommand("encrypted-id", Guid.NewGuid(), PartyRoleType.Customer, DateTime.UtcNow, null);
        var existingEntity = new Entity { Id = decryptedGuid };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _partyRepository.GetByIdAsync(command.PartyId, Arg.Any<CancellationToken>())
            .Returns((PartyKernel.Domain.Entities.Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
