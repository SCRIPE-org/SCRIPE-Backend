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

public sealed class UpdateStaffMemberCommandHandlerTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateStaffMemberCommandHandler _handler;

    public UpdateStaffMemberCommandHandlerTests()
    {
        _handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _userReader,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            IdentityUserId = null,
            FirstName = "Layla",
            LastName = "Haddad",
            Email = "layla.haddad@academy.eg",
            JobTitle = "Assistant Coach",
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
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
        existing.JobTitle.Should().Be("Head Coach");
        existing.FirstName.Should().Be("Layla");
        existing.IdentityUserId.Should().BeNull();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);

        var command = new UpdateStaffMemberCommand(
            "bad",
            null,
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

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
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

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenAdminExistsInSameTenant()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("encrypted-admin-id").Returns(adminId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _adminReader
            .GetByIdAsync(tenantId, adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminSummary(adminId, tenantId, "admin1", "admin1@example.com"));

        var command = new UpdateStaffMemberCommand(
            "enc-id",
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
        existing.IdentityUserId.Should().Be(adminId);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenUserExistsInSameTenant()
    {
        // Arrange — Admin lookup misses first, then User lookup succeeds: the field is
        // ambiguous between the two Identity aggregate types, so both are tried.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("encrypted-user-id").Returns(userId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _adminReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(userId, tenantId, "user1", "user1@example.com"));

        var command = new UpdateStaffMemberCommand(
            "enc-id",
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
        existing.IdentityUserId.Should().Be(userId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdentityUserIdIsForeignTenantOrNonExistent()
    {
        // Arrange — neither reader resolves it. Foreign-tenant and "does not exist" are
        // intentionally indistinguishable by the readers' own enumeration-safe contract.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("encrypted-foreign-id").Returns(foreignId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _adminReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found."));
        _userReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateStaffMemberCommand(
            "enc-id",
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
        existing.IdentityUserId.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdentityUserIdIsMalformed()
    {
        // Arrange — not a decryptable token at all (garbage/tampered input), so this must
        // fail closed before ever reaching the tenant-scoped reader checks.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            "enc-id",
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
        existing.IdentityUserId.Should().BeNull();
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipIdentityUserValidation_WhenStaffMemberHasNoTenant()
    {
        // Arrange — system-level staff member (TenantId null): no tenant context to
        // validate the cross-module reference against, so the pre-existing behavior
        // (unvalidated assignment) is preserved rather than inventing new rules for this
        // edge case.
        var id = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = null,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("encrypted-identity-id").Returns(identityUserId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            "enc-id",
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
        result.IsSuccess.Should().BeTrue();
        existing.IdentityUserId.Should().Be(identityUserId);
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
