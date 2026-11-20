using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Commands;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Tests.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class DeleteWorkItemCommandHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IWorkManagementUnitOfWork _unitOfWork =
        Substitute.For<IWorkManagementUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly DeleteWorkItemCommandHandler _handler;

    public DeleteWorkItemCommandHandlerTests()
    {
        _handler = new DeleteWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenDeleted()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        _idEncryption.TryDecrypt("invalid").Returns(Guid.Empty);

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("invalid"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalDeletesSystemLevelTask()
    {
        // P1 ownership guard: tenant admin must not delete a TenantId=null system task.
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)Guid.NewGuid());
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
    }

    [Fact]
    public async Task Handle_ShouldAllowSystemPrincipalToDeleteSystemLevelTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true); // system principal, not merely tenant-less

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(systemTask);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDeleteScopeIsOwnAndEntityBelongsToAnotherActor()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var otherActorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Colleague task",
            CreatedBy = otherActorId,
            AssignedToId = otherActorId,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.delete"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowDelete_WhenDeleteScopeIsOwnAndCallerIsCreator()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Own created task",
            CreatedBy = actorId,
            AssignedToId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.delete"] = "own",
            }
        );

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowDelete_WhenDeleteScopeIsOwnAndCallerIsAssignee()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Own assigned task",
            CreatedBy = Guid.NewGuid(),
            AssignedToId = actorId,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(actorId);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.delete"] = "own",
            }
        );

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenDeleteScopeIsOwnAndCallerIdIsNull()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Task",
            CreatedBy = null,
            AssignedToId = null,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns((Guid?)null);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.delete"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldExemptSystemProtectedAdmin_FromOwnScopeOnDelete()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Task",
            CreatedBy = Guid.NewGuid(),
            AssignedToId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(actorId);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.delete"] = "own",
            }
        );

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existing);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantlessSuperAdminTargetsTenantOwnedTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var tenantTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = Guid.NewGuid(),
            Title = "Tenant A task",
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(tenantTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new DeleteWorkItemCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
