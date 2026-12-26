using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactRole;

public sealed class DeleteContactRoleCommandHandlerTests
{
    private readonly IContactRoleRepository _repository = Substitute.For<IContactRoleRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DeleteContactRoleCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public DeleteContactRoleCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new DeleteContactRoleCommandHandler(_repository, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        // Arrange
        var decryptedGuid = Guid.NewGuid();
        var command = new DeleteContactRoleCommand(decryptedGuid);
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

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
        var command = new DeleteContactRoleCommand(Guid.Empty);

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
        var decryptedGuid = Guid.NewGuid();
        var command = new DeleteContactRoleCommand(decryptedGuid);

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
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsMissingTenantContextBeforeRepositoryAccess()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new DeleteContactRoleCommand(Guid.NewGuid()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsRoleFromAnotherTenant()
    {
        var roleId = Guid.NewGuid();
        _repository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = roleId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteContactRoleCommand(roleId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
