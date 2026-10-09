using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Application.Abstractions;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.Party;

public sealed class DeletePartyCommandHandlerTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IPartyTenantUsageStore _partyUsage = Substitute.For<IPartyTenantUsageStore>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DeletePartyCommandHandler _handler;

    public DeletePartyCommandHandlerTests()
    {
        _handler = new DeletePartyCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _partyUsage, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        // Arrange
        var command = new DeletePartyCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        _repository.Received(1).Delete(existingEntity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new DeletePartyCommand("invalid-id");
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var command = new DeletePartyCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
