using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffMember;

public sealed class CreateStaffMemberCommandHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateStaffMemberCommandHandler _handler;

    public CreateStaffMemberCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _handler = new CreateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _userReader,
            _l,
            _currentUser,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-id");

        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantId_FromCurrentUser()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenAdminExistsInCallersTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("encrypted-admin-id").Returns(adminId);
        _adminReader
            .GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
            "encrypted-admin-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.IdentityUserId.Should().Be(adminId);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenUserExistsInCallersTenant()
    {
        // Arrange — Admin lookup misses first, then User lookup succeeds: the field is
        // ambiguous between the two Identity aggregate types, so both are tried.
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("encrypted-user-id").Returns(userId);
        _adminReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(userId, tenantId, "user1", "user1@example.com"));

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
            "encrypted-user-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.IdentityUserId.Should().Be(userId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdentityUserIdIsForeignTenantOrNonExistent()
    {
        // Arrange — neither reader resolves it. Foreign-tenant and "does not exist" are
        // intentionally indistinguishable by the readers' own enumeration-safe contract.
        var tenantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-foreign-id").Returns(foreignId);
        _adminReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _userReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreateStaffMemberCommand(
            "encrypted-foreign-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdentityUserIdIsMalformed()
    {
        // Arrange — not a decryptable token at all (garbage/tampered input), so this must
        // fail closed before ever reaching the tenant-scoped reader checks.
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);

        var command = new CreateStaffMemberCommand(
            "not-a-real-token",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // Arrange — a platform Super Admin with no tenant context (no drill-down/impersonation
        // into a tenant) must be rejected outright, not silently create a NULL-TenantId row: the
        // global tenant query filter (BaseDbContext.ApplyTenantFilterForEntity) treats
        // TenantId == null as visible to every tenant, so a null-tenant StaffMember would leak
        // cross-tenant. _currentUser.TenantId is left unset here, so it defaults to null.
        var identityUserId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-identity-id").Returns(identityUserId);

        var command = new CreateStaffMemberCommand(
            "encrypted-identity-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            "Head Coach",
            true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
