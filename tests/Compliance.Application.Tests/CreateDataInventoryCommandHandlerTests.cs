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
/// DataInventoryItem.TenantId is nullable -- "platform-seeded or tenant-specific" per its doc
/// comment. compliance_data_inventory.manage is an ordinary (non-PlatformOnly) permission any
/// tenant admin can hold, and the Create handler used to trust request.TenantId's own value (a
/// Guid.Empty sentinel meant "make it global") to decide whether the new row went global, with
/// nothing tying that decision to who the caller actually was. The handler now derives authority
/// independently from ICurrentUser (mirroring UpdateDataInventoryCommandHandler's ownership
/// guard) instead of trusting the request: the caller's own ambient tenant always wins when
/// present and overrides whatever the request carried, so only a true no-tenant (platform-level)
/// caller can end up minting a global row.
/// </summary>
public sealed class CreateDataInventoryCommandHandlerTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateDataInventoryCommandHandler _handler;

    public CreateDataInventoryCommandHandlerTests()
    {
        _handler = new CreateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);
    }

    private static CreateDataInventoryCommand Command(Guid tenantId) =>
        new(tenantId, "Identity", "User", "Email", "PII", null, true, true, "Consent");

    [Fact]
    public async Task Handle_PlatformLevelCaller_CreatesGenuineGlobalRow()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        DataInventoryItem? saved = null;
        await _repository.AddAsync(
            Arg.Do<DataInventoryItem>(i => saved = i),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!
            .TenantId.Should()
            .BeNull(
                "a genuine platform-level caller (no ambient tenant) may mint a shared/global reference row"
            );
    }

    [Fact]
    public async Task Handle_TenantScopedCaller_AlwaysGetsOwnTenantStamped_EvenIfRequestCarriesGlobalSentinel()
    {
        // The security-relevant case: previously the handler trusted request.TenantId == Guid.Empty
        // to mean "create a global row", regardless of who was actually calling. Through the real
        // controller this couldn't yet happen (TenantId is server-derived from the current user,
        // never client input) -- but compliance_data_inventory.manage is an ordinary permission any
        // tenant admin can hold, so the handler itself must not depend on that being true forever.
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        DataInventoryItem? saved = null;
        await _repository.AddAsync(
            Arg.Do<DataInventoryItem>(i => saved = i),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!
            .TenantId.Should()
            .Be(
                tenantId,
                "a tenant-scoped caller must never be able to mint a global row just because the request carried the global-looking sentinel"
            );
    }

    [Fact]
    public async Task Handle_TenantScopedCaller_WithOwnTenantInRequest_StampsOwnTenant()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        DataInventoryItem? saved = null;
        await _repository.AddAsync(
            Arg.Do<DataInventoryItem>(i => saved = i),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(tenantId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved!.TenantId.Should().Be(tenantId);
    }
}
