using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.Party;

public sealed class CreatePartyCommandHandlerTests
{
    private readonly IPartyRepository _repository = Substitute.For<IPartyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IPartyTenantUsageStore _partyUsage = Substitute.For<IPartyTenantUsageStore>();
    private readonly CreatePartyCommandHandler _handler;

    public CreatePartyCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _featureChecker.IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);
        _partyUsage.TryReserveAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);

        _handler = new CreatePartyCommandHandler(_repository, _idEncryption, _unitOfWork, _adminReader, _userReader, _l, _currentUser, _featureChecker, _partyUsage);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", null, null);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");

        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        // Arrange — tenant scope must come from ICurrentUser, never the payload
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var command = new CreatePartyCommand(PartyType.Organization, "Nadi Al-Riyada", null, null);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.Type.Should().Be(PartyType.Organization);
        captured.DisplayName.Should().Be("Nadi Al-Riyada");
    }

    [Fact]
    public async Task Handle_ShouldAssignLinkedAdminId_WhenAdminExistsInCallersTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _adminReader.GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", adminId, null);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.LinkedAdminId.Should().Be(adminId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLinkedAdminIdIsForeignOrNonExistent()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var foreignAdminId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _adminReader.GetByIdAsync(tenantId, foreignAdminId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", foreignAdminId, null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLinkedUserIdIsForeignOrNonExistent()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var foreignUserId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _userReader.GetByIdAsync(tenantId, foreignUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", null, foreignUserId);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext()
    {
        // P0 fix: a null TenantId (e.g. a platform Super Admin with no tenant context) must
        // never reach entity construction — BaseDbContext's global tenant query filter treats a
        // NULL TenantId row as visible to every tenant, turning a missing guard into a live
        // cross-tenant leak. This also closes a second, related bug: GetLimitAsync for a
        // no-tenant caller previously fell back to Guid.Empty and always rejected on the
        // feature's default limit of 0 — the guard now makes that quota-check code unreachable
        // for a no-tenant caller instead.
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", null, null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker.DidNotReceive().GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectEmptyTenantContext()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var command = new CreatePartyCommand(PartyType.Person, "Layla Haddad", null, null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker.DidNotReceive().GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }
}
