using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.OrganizationProfile;

public sealed class DeletePartyOrganizationCommandHandlerTests
{
    private readonly IPartyOrganizationRepository _repository =
        Substitute.For<IPartyOrganizationRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly DeletePartyOrganizationCommandHandler _handler;

    public DeletePartyOrganizationCommandHandlerTests()
    {
        _handler = new DeletePartyOrganizationCommandHandler(_repository, _l);
    }

    [Fact]
    public async Task Handle_ShouldRejectIndependentSubtypeDeletion()
    {
        // Arrange
        var command = new DeletePartyOrganizationCommand(Guid.NewGuid());
        var decryptedGuid = command.Id;
        var existingEntity = new Entity { Id = decryptedGuid };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        result.Error.Message.Should().Contain("Delete the owning Contact");
        _repository.DidNotReceive().Delete(existingEntity);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new DeletePartyOrganizationCommand(Guid.Empty);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var command = new DeletePartyOrganizationCommand(Guid.NewGuid());
        var decryptedGuid = command.Id;

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
    }
}
