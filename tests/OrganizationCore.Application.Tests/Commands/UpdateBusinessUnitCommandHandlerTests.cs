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

using Entity = OrganizationCore.Domain.Entities.BusinessUnit;

public sealed class UpdateBusinessUnitCommandHandlerTests
{
    private readonly IBusinessUnitRepository _repository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly ILegalEntityRepository _legalEntityRepository =
        Substitute.For<ILegalEntityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateBusinessUnitCommandHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public UpdateBusinessUnitCommandHandlerTests()
    {
        _handler = new UpdateBusinessUnitCommandHandler(
            _repository,
            _legalEntityRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        // Arrange
        var newLegalEntityId = Guid.NewGuid();
        var newParentBusinessUnitId = Guid.NewGuid();
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            LegalEntityId = Guid.NewGuid(),
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(newLegalEntityId);
        _legalEntityRepository
            .GetByIdAsync(newLegalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = newLegalEntityId,
                    TenantId = _ownTenantId,
                }
            );
        _idEncryption.TryDecrypt(command.ParentBusinessUnitId!).Returns(newParentBusinessUnitId);
        _repository
            .GetByIdAsync(newParentBusinessUnitId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = newParentBusinessUnitId, TenantId = _ownTenantId });
        _repository
            .GetAncestorIdsAsync(newParentBusinessUnitId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingEntity.Name.Should().Be(command.Name);
        existingEntity.LegalEntityId.Should().Be(newLegalEntityId);
        existingEntity.ParentBusinessUnitId.Should().Be(newParentBusinessUnitId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var command = new UpdateBusinessUnitCommand(
            "invalid-id",
            "Updated Name",
            "encrypted-legal-entity-id",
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
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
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
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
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

        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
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
    public async Task Handle_ShouldReturnNotFound_WhenLegalEntityDoesNotExist()
    {
        // Arrange -- recovery: LegalEntityId/ParentBusinessUnitId were previously assigned
        // with zero existence/tenant check.
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            null
        );
        var decryptedGuid = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.LegalEntity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existingEntity.LegalEntityId.Should().NotBe(legalEntityId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenParentBusinessUnitDoesNotExist()
    {
        // Arrange
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );
        var decryptedGuid = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var parentBusinessUnitId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            TenantId = _ownTenantId,
        };

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = _ownTenantId,
                }
            );
        _idEncryption.TryDecrypt(command.ParentBusinessUnitId!).Returns(parentBusinessUnitId);
        _repository
            .GetByIdAsync(parentBusinessUnitId, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Cycle prevention (recovery gap #1: no cycle-prevention on ParentBusinessUnitId) ----

    [Fact]
    public async Task Handle_ShouldRejectReparent_WhenProposedParentIsTheUnitItself()
    {
        // Arrange -- self-parenting: PUT with parentBusinessUnitId == the unit's own id.
        var decryptedGuid = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Old Name",
            TenantId = _ownTenantId,
        };
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            "encrypted-self-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = _ownTenantId,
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
    public async Task Handle_ShouldRejectReparent_WhenProposedParentsAncestorChainContainsTheUnit()
    {
        // Arrange -- multi-node cycle: unit -> A -> B -> unit. Reparenting "unit" under B (whose
        // own ancestor chain already contains "unit") would close the loop.
        var unitId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = unitId,
            Name = "Old Name",
            TenantId = _ownTenantId,
        };
        var proposedParent = new Entity { Id = proposedParentId, TenantId = _ownTenantId };
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(unitId);
        _repository.GetByIdAsync(unitId, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = _ownTenantId,
                }
            );
        _idEncryption.TryDecrypt("encrypted-parent-id").Returns(proposedParentId);
        _repository
            .GetByIdAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns(proposedParent);
        // proposedParent's own ancestor chain already contains unitId -- assigning proposedParent
        // as unit's parent would close a loop.
        _repository
            .GetAncestorIdsAsync(proposedParentId, Arg.Any<CancellationToken>())
            .Returns([unitId]);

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
        var unitId = Guid.NewGuid();
        var proposedParentId = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = unitId,
            Name = "Old Name",
            TenantId = _ownTenantId,
        };
        var proposedParent = new Entity { Id = proposedParentId, TenantId = _ownTenantId };
        var command = new UpdateBusinessUnitCommand(
            "encrypted-id",
            "Updated Name",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );

        _currentUser.TenantId.Returns(_ownTenantId);
        _idEncryption.TryDecrypt(command.Id).Returns(unitId);
        _repository.GetByIdAsync(unitId, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = _ownTenantId,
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
        existingEntity.ParentBusinessUnitId.Should().Be(proposedParentId);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
