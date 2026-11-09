using AwesomeAssertions;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.DataInventory;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// F-77: DataInventoryItemResponse previously had no field distinguishing a tenant-owned row from
/// a platform-global (TenantId = null) row, even though DataInventorySearchSpec intentionally mixes
/// both kinds of rows into a single paged list for tenant admins. Frontend consumers could not tell
/// them apart. IsGlobal (computed as TenantId == null) closes that gap.
/// </summary>
public sealed class GetDataInventoryQueryHandlerTests
{
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly GetDataInventoryQueryHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid TenantOwnedItemId = Guid.NewGuid();
    private static readonly Guid GlobalItemId = Guid.NewGuid();

    public GetDataInventoryQueryHandlerTests()
    {
        _handler = new GetDataInventoryQueryHandler(_repository, _enc);
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc-" + ci.Arg<Guid>());
    }

    [Fact]
    public async Task Handle_ReturnsIsGlobalTrue_ForPlatformGlobalRow_AndFalse_ForTenantOwnedRow()
    {
        var tenantOwned = new DataInventoryItem
        {
            Id = TenantOwnedItemId,
            TenantId = TenantId,
            ModuleName = "Identity",
            EntityName = "User",
            FieldName = "Email",
            DataCategory = "Contact",
            LegalBasis = "consent",
        };
        var global = new DataInventoryItem
        {
            Id = GlobalItemId,
            TenantId = null,
            ModuleName = "Identity",
            EntityName = "Admin",
            FieldName = "PhoneNumber",
            DataCategory = "Contact",
            LegalBasis = "contract",
        };

        _repository
            .ListPagedAsync(
                Arg.Any<ISpecification<DataInventoryItem>>(),
                1,
                20,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                (
                    (IReadOnlyList<DataInventoryItem>)
                        new List<DataInventoryItem> { tenantOwned, global },
                    2
                )
            );

        var result = await _handler.Handle(
            new GetDataInventoryQuery(TenantId, 1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var payload = result.Value!;
        var itemsProp = payload.GetType().GetProperty("items");
        itemsProp.Should().NotBeNull();
        var items = (List<DataInventoryItemResponse>)itemsProp!.GetValue(payload)!;

        items.Should().HaveCount(2);

        var tenantOwnedResponse = items.Single(i => i.FieldName == "Email");
        tenantOwnedResponse
            .IsGlobal.Should()
            .BeFalse("the row has a concrete TenantId and belongs to the caller's tenant");

        var globalResponse = items.Single(i => i.FieldName == "PhoneNumber");
        globalResponse
            .IsGlobal.Should()
            .BeTrue("the row has TenantId == null and is platform-shared reference data");
    }
}
