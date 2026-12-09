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

using Entity = OrganizationCore.Domain.Entities.Department;

public sealed class UpdateDepartmentCommandHandlerTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly UpdateDepartmentCommandHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public UpdateDepartmentCommandHandlerTests()
    {
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new UpdateDepartmentCommandHandler(
            _repository,
            _branchRepository,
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
        var newBranchId = Guid.NewGuid();
        var newParentDepartmentId = Guid.NewGuid();
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(newBranchId);
        _branchRepository
            .GetByIdAsync(newBranchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = newBranchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt(command.ParentDepartmentId!).Returns(newParentDepartmentId);
        _repository
            .GetByIdAsync(newParentDepartmentId, Arg.Any<CancellationToken>())
            .Returns(
                new Entity
                {
                    Id = newParentDepartmentId,
                    TenantId = _ownTenantId,
                    BranchId = newBranchId,
                    IsActive = true,
                }
            );
        _repository
            .GetAncestorIdsAsync(newParentDepartmentId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.BranchId.Should().Be(newBranchId);
        existingEntity.ParentDepartmentId.Should().Be(newParentDepartmentId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new UpdateDepartmentCommand(
            "invalid-id",
            "Updated Name",
            "encrypted-branch-id",
            null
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
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            null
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
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            null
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

        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            null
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
    public async Task Handle_ShouldReturnNotFound_WhenBranchDoesNotExist()
    {
        // Arrange -- recovery: BranchId/ParentDepartmentId were previously assigned with
        // zero existence/tenant check.
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            null
        );
        var decryptedGuid = Guid.NewGuid();
        var newBranchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(newBranchId);
        _branchRepository
            .GetByIdAsync(newBranchId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.Branch?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.BranchId.Should().NotBe(newBranchId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenParentDepartmentDoesNotExist()
    {
        // Arrange
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var parentDepartmentId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt(command.ParentDepartmentId!).Returns(parentDepartmentId);
        _repository
            .GetByIdAsync(parentDepartmentId, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Cycle prevention (recovery gap #1: no cycle-prevention on ParentDepartmentId) ----

    [Fact]
    public async Task Handle_ShouldRejectReparent_WhenProposedParentIsTheDepartmentItself()
    {
        // Arrange -- self-parenting: PUT with parentDepartmentId == the department's own id.
        var decryptedGuid = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            BranchId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            "encrypted-self-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt("encrypted-self-id").Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _repository
            .GetAncestorIdsAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.CompositionCycle);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectReparent_WhenProposedParentsAncestorChainContainsTheDepartment()
    {
        // Arrange -- multi-node cycle: dept -> A -> B -> dept. Reparenting "dept" under B (whose
        // own ancestor chain already contains "dept") would close the loop.
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            Name = "Old Name",
            BranchId = branchId,
            TenantId = _ownTenantId,
        };
        var proposedParent = new Entity
        {
            Id = proposedParentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            IsActive = true,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(proposedParentId);
        _repository
            .GetByIdAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(proposedParent);
        // proposedParent's own ancestor chain already contains departmentId -- assigning
        // proposedParent as department's parent would close a loop.
        _repository
            .GetAncestorIdsAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns([departmentId]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.CompositionCycle);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowReparent_WhenProposedParentIsUnrelated()
    {
        // Arrange -- an ordinary, non-cyclic reparent must still succeed.
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            Name = "Old Name",
            BranchId = branchId,
            TenantId = _ownTenantId,
        };
        var proposedParent = new Entity
        {
            Id = proposedParentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            IsActive = true,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(proposedParentId);
        _repository
            .GetByIdAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(proposedParent);
        _repository
            .GetAncestorIdsAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingEntity.ParentDepartmentId.Should().Be(proposedParentId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateBilingualFieldsCodeDescriptionAndStatus()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            Code = "OLD-01",
            Name = "Old Name",
            NameEn = "Old Name",
            NameAr = "اسم قديم",
            IsActive = true,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "New Name",
            "encrypted-branch-id",
            null,
            Code: "  new-01 ",
            NameEn: "New Name",
            NameAr: "اسم جديد",
            Description: "Updated description",
            IsActive: false
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.Code.Should().Be("NEW-01");
        existingEntity.NameEn.Should().Be("New Name");
        existingEntity.NameAr.Should().Be("اسم جديد");
        existingEntity.Description.Should().Be("Updated description");
        existingEntity.IsActive.Should().BeFalse();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenCodeAlreadyExistsOnAnotherDepartment()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            Code = "OLD-01",
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated",
            "encrypted-branch-id",
            null,
            Code: "DUP-01",
            NameEn: "Updated",
            NameAr: "محدث"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _repository
            .ExistsByCodeAsync(_ownTenantId, "DUP-01", departmentId, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenTargetBranchIsInactive()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated",
            "encrypted-branch-id",
            null
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = false,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldReturnForbidden_WhenTargetBranchIsCrossTenantOrNullTenant(
        bool isNullTenant
    )
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = Guid.NewGuid(),
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated",
            "encrypted-branch-id",
            null
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = isNullTenant ? null : Guid.NewGuid(),
                    IsActive = true,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenParentDepartmentBelongsToDifferentBranch()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
        };
        var command = new UpdateDepartmentCommand(
            "encrypted-id",
            "Updated",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(departmentId);
        _repository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(parentId);
        _repository
            .GetByIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Entity
                {
                    Id = parentId,
                    TenantId = _ownTenantId,
                    BranchId = otherBranchId,
                    IsActive = true,
                }
            );
        _repository
            .GetAncestorIdsAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
