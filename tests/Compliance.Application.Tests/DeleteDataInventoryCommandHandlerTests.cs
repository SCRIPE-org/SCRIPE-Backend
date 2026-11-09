using AwesomeAssertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.DataInventory;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// Same defect class as UpdateDataInventoryCommandHandler (F-35): DataInventoryItem.TenantId is
/// nullable, so a null (shared/global) or foreign-tenant row is reachable through the ambient
/// query filter, and the Delete handler had zero ownership check before soft-deleting it via the
/// repository's Delete() (which BaseDbContext's audit interceptor converts to a soft-delete, not
/// a hard row removal -- still an unauthorized hide/removal-from-view of shared or foreign data).
/// </summary>
public sealed class DeleteDataInventoryCommandHandlerTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly DeleteDataInventoryCommandHandler _handler;

    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    public DeleteDataInventoryCommandHandlerTests()
    {
        _handler = new DeleteDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);
    }

    [Fact]
    public async Task Handle_OwnTenantRow_Deleted()
    {
        _currentUser.TenantId.Returns(TenantId);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = TenantId,
            ModuleName = "Mine",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(item);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GlobalRow_RejectedForTenantScopedCaller_NotDeleted()
    {
        _currentUser.TenantId.Returns(TenantId);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeFalse(
                "a tenant-scoped caller must not be able to delete shared/global reference data"
            );
        _repository.DidNotReceive().Delete(Arg.Any<DataInventoryItem>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GlobalRow_AllowedForPlatformLevelCaller()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue("a platform-level caller with no ambient tenant retains unrestricted access");
        _repository.Received(1).Delete(item);
    }

    [Fact]
    public async Task Handle_ForeignTenantRow_Rejected()
    {
        _currentUser.TenantId.Returns(TenantId);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = Guid.NewGuid(),
            ModuleName = "Foreign",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        _repository.DidNotReceive().Delete(Arg.Any<DataInventoryItem>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ItemNotFound_ReturnsNotFound()
    {
        _repository
            .GetByIdAsync(ItemId, Arg.Any<CancellationToken>())
            .Returns((DataInventoryItem?)null);

        var result = await _handler.Handle(
            new DeleteDataInventoryCommand(ItemId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        _repository.DidNotReceive().Delete(Arg.Any<DataInventoryItem>());
    }
}
