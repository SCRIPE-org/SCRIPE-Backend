using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Events;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.Team;

public sealed class DeleteTeamCommandHandlerTests
{
    private readonly ITeamRepository _repository = Substitute.For<ITeamRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly DeleteTeamCommandHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public DeleteTeamCommandHandlerTests()
    {
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new DeleteTeamCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        // Arrange
        var command = new DeleteTeamCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _ownTenantId };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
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
    public async Task Handle_RaisesEntityDeletedEvent_BeforeDeletingSoAReferenceCanBeCleared()
    {
        // A stored EntityReference/UserReference value pointing at this team must be cleared when
        // it is deleted -- see Team.RaiseDeletedEvent. The event must be on the entity BEFORE
        // Delete runs, in the same unit of work, so it reaches the outbox in the same transaction
        // as the delete itself (same ordering as DeletePersonProfileCommandHandler).
        var command = new DeleteTeamCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = tenantId };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        await _handler.Handle(command, CancellationToken.None);

        existingEntity.DomainEvents.Should().HaveCount(1);
        var raised = existingEntity
            .DomainEvents.Single()
            .Should()
            .BeOfTypeAndWhich<EntityDeletedEvent>()
            .Subject;
        raised.EntityTypeKey.Should().Be("organization.team");
        raised.EntityId.Should().Be(decryptedGuid);
        raised.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new DeleteTeamCommand("invalid-id");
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
        var command = new DeleteTeamCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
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
    public async Task Handle_ShouldReturnForbidden_WhenEntityBelongsToDifferentTenant()
    {
        // Arrange -- recovery: same shape as fixed Compliance F-35.
        var callerTenantId = Guid.NewGuid();
        var entityTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(callerTenantId);

        var command = new DeleteTeamCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = entityTenantId };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);

        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
