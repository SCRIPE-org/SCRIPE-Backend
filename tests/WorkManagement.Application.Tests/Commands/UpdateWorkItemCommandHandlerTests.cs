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
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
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
            _userReader,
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
        _userReader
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
}
