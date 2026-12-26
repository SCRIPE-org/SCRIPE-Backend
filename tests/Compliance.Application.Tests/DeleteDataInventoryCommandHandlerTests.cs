using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.DataInventory;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// Only the owning tenant or a platform administrator may mark an inventory row deleted.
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
        item.IsDeleted.Should().BeTrue();
        item.DeletedAt.HasValue.Should().BeTrue();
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

        result.IsSuccess.Should().BeFalse();
        item.IsDeleted.Should().BeFalse();
        item.DeletedAt.HasValue.Should().BeFalse();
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

        result.IsSuccess.Should().BeTrue();
        item.IsDeleted.Should().BeTrue();
        item.DeletedAt.HasValue.Should().BeTrue();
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
        item.IsDeleted.Should().BeFalse();
        item.DeletedAt.HasValue.Should().BeFalse();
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
