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

public sealed class UpdateWorkItemCommandHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IWorkManagementUnitOfWork _unitOfWork =
        Substitute.For<IWorkManagementUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateWorkItemCommandHandler _handler;

    public UpdateWorkItemCommandHandlerTests()
    {
        _handler = new UpdateWorkItemCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _currentUser,
            _l
        );
    }

    private static UpdateWorkItemCommand Command(
        WorkItemStatus status = WorkItemStatus.InProgress,
        Guid? assignedToId = null
    ) =>
        new(
            "encrypted-id",
            "Updated title",
            "Updated desc",
            status,
            WorkItemPriority.High,
            null,
            assignedToId,
            true
        );

    [Fact]
    public async Task Handle_ShouldUpdate_WhenSuccessful()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Title.Should().Be("Updated title");
        existing.Priority.Should().Be(WorkItemPriority.High);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCompletedAt_OnTransitionToTerminal()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.InProgress,
            Priority = WorkItemPriority.Normal,
            CompletedAt = null,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);

        await _handler.Handle(Command(WorkItemStatus.Done), CancellationToken.None);

        existing.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_ShouldClearCompletedAt_OnReopen()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Done,
            Priority = WorkItemPriority.Normal,
            CompletedAt = DateTime.UtcNow,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);

        await _handler.Handle(Command(WorkItemStatus.InProgress), CancellationToken.None);

        existing.CompletedAt.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        _idEncryption.TryDecrypt("encrypted-id").Returns(Guid.Empty);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTargetsSystemLevelTask()
    {
        // P1 ownership guard: tenant admin must not mutate a TenantId=null system task.
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)Guid.NewGuid());
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        systemTask.Title.Should().Be("Global");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // F-29: AssignedToId existence/tenant-ownership validation.

    [Fact]
    public async Task Handle_ShouldUpdateAssignedToId_WhenAdminExistsInEntitysTenant()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _adminReader
            .GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        var result = await _handler.Handle(Command(assignedToId: adminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.AssignedToId.Should().Be(adminId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAssignedToIdIsForeignOrNonExistent()
    {
        var tenantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _adminReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            Command(assignedToId: foreignId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.AssignedToId.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenUpdateScopeIsOwnAndEntityBelongsToAnotherActor()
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
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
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
                ["work-items.update"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.Title.Should().Be("Colleague task");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowUpdate_WhenUpdateScopeIsOwnAndCallerIsCreator()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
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
                ["work-items.update"] = "own",
            }
        );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Title.Should().Be("Updated title");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowUpdate_WhenUpdateScopeIsOwnAndCallerIsAssignee()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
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
                ["work-items.update"] = "own",
            }
        );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Title.Should().Be("Updated title");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenUpdateScopeIsOwnAndCallerIdIsNull()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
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
                ["work-items.update"] = "own",
            }
        );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldExemptSuperAdmin_FromOwnScopeOnUpdate()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existing = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            Title = "Old",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
            CreatedBy = Guid.NewGuid(),
            AssignedToId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(actorId);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["work-items.update"] = "own",
            }
        );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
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
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(tenantTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        tenantTask.Title.Should().Be("Tenant A task");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowUpdate_WhenTenantlessSuperAdminTargetsSystemLevelTask()
    {
        var decryptedGuid = Guid.NewGuid();
        var systemTask = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            Title = "Global task",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
        };

        _idEncryption.TryDecrypt("encrypted-id").Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemTask);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        systemTask.Title.Should().Be("Updated title");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
