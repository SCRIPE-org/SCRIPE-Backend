using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.Team;

public sealed class UpdateTeamCommandHandlerTests
{
    private readonly ITeamRepository _repository = Substitute.For<ITeamRepository>();
    private readonly IDepartmentRepository _departmentRepository =
        Substitute.For<IDepartmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly UpdateTeamCommandHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public UpdateTeamCommandHandlerTests()
    {
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new UpdateTeamCommandHandler(
            _repository,
            _departmentRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        // Arrange
        var existingDepartmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var newDepartmentId = Guid.NewGuid();
        var command = new UpdateTeamCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-department-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            DepartmentId = existingDepartmentId,
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.DepartmentId).Returns(newDepartmentId);
        _departmentRepository
            .GetByIdAsync(existingDepartmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = existingDepartmentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                }
            );
        _departmentRepository
            .GetByIdAsync(newDepartmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = newDepartmentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                }
            );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.DepartmentId.Should().Be(newDepartmentId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new UpdateTeamCommand(
            "invalid-id",
            "Updated Name",
            "encrypted-department-id"
        );
        _idEncryption.TryDecrypt(command.Id).Returns(Guid.Empty);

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
        var command = new UpdateTeamCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-department-id"
        );
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityIsSoftDeleted()
    {
        // Arrange
        var command = new UpdateTeamCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-department-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            IsDeleted = true,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenEntityBelongsToDifferentTenant()
    {
        // Arrange -- recovery: same shape as fixed Compliance F-35.
        var callerTenantId = Guid.NewGuid();
        var entityTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(callerTenantId);

        var command = new UpdateTeamCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-department-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            TenantId = entityTenantId,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        existingEntity.Name.Should().Be("Old Name");

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDepartmentDoesNotExist()
    {
        // Arrange -- recovery: DepartmentId was previously assigned with zero existence/tenant check.
        var command = new UpdateTeamCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-department-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingDepartmentId = Guid.NewGuid();
        var newDepartmentId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            DepartmentId = existingDepartmentId,
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.DepartmentId).Returns(newDepartmentId);
        _departmentRepository
            .GetByIdAsync(existingDepartmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = existingDepartmentId,
                    TenantId = _ownTenantId,
                    BranchId = Guid.NewGuid(),
                }
            );
        _departmentRepository
            .GetByIdAsync(newDepartmentId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.Department?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.DepartmentId.Should().NotBe(newDepartmentId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
