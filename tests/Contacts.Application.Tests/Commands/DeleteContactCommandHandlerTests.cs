using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using TestCommon.Helpers;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.Contact;

public sealed class DeleteContactCommandHandlerTests
{
    private readonly IContactRepository _repository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IContactTenantUsageStore _contactUsage =
        Substitute.For<IContactTenantUsageStore>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DeleteContactCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public DeleteContactCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new DeleteContactCommandHandler(
            _repository,
            _unitOfWork,
            _l,
            _contactUsage,
            _currentUser
        );
    }

    [Fact]
    public void Delete_command_invalidates_contact_and_contact_point_read_caches()
    {
        var command = new DeleteContactCommand(Guid.NewGuid());

        command.CachePrefixesToInvalidate.Should().Contain("Contacts:");
        command.CachePrefixesToInvalidate.Should().Contain("ContactPoints:");
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        // Arrange
        var command = new DeleteContactCommand(Guid.NewGuid());
        var decryptedGuid = command.Id;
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
        await _contactUsage.Received(1).ReleaseAsync(_tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new DeleteContactCommand(Guid.Empty);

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
        var command = new DeleteContactCommand(Guid.NewGuid());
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
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectMissingTenantContextBeforeRepositoryAccess()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new DeleteContactCommand(Guid.NewGuid()),
            CancellationToken.None
        );

        result
            .ShouldBeFailure(ErrorCodes.NotAuthenticated)
            .Type.Should()
            .Be(ErrorType.Unauthorized);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _contactUsage
            .DidNotReceive()
            .ReleaseAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldHideContactOwnedByAnotherTenant()
    {
        var contactId = Guid.NewGuid();
        _repository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = contactId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteContactCommand(contactId),
            CancellationToken.None
        );

        result.ShouldBeFailure(ErrorCodes.NotFound).Type.Should().Be(ErrorType.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _contactUsage
            .DidNotReceive()
            .ReleaseAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
