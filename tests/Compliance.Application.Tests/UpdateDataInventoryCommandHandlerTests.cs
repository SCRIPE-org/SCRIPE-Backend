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
/// DataInventoryItem.TenantId is nullable -- a null row is shared/global reference data,
/// visible (and, before this fix, writable) by every tenant since the global query filter is
/// "TenantId == null OR TenantId == CurrentTenantId". Any tenant admin holding the ordinary
/// compliance_data_inventory.manage permission could silently overwrite platform-global rows.
/// </summary>
public sealed class UpdateDataInventoryCommandHandlerTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateDataInventoryCommandHandler _handler;

    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    public UpdateDataInventoryCommandHandlerTests()
    {
        _handler = new UpdateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);
    }

    private static UpdateDataInventoryCommand BuildCommand() =>
        new(ItemId, "Identity", "User", "Email", "PII", null, true, true, "Consent");

    [Fact]
    public async Task Handle_OwnTenantRow_Updated()
    {
        _currentUser.TenantId.Returns(TenantId);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = TenantId,
            ModuleName = "Old",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        item.ModuleName.Should().Be("Identity");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GlobalRow_RejectedForTenantScopedCaller_NotModified()
    {
        _currentUser.TenantId.Returns(TenantId);
        var item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = null,
            ModuleName = "Shared",
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(item);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse(
                "a tenant-scoped caller must not silently overwrite shared/global reference data"
            );
        item.ModuleName.Should().Be("Shared");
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

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue("a platform-level caller with no ambient tenant retains unrestricted access");
        item.ModuleName.Should().Be("Identity");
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

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
