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

public sealed class CreateBusinessUnitCommandHandlerTests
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
    private readonly CreateBusinessUnitCommandHandler _handler;

    public CreateBusinessUnitCommandHandlerTests()
    {
        _handler = new CreateBusinessUnitCommandHandler(
            _repository,
            _legalEntityRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var legalEntityId = Guid.NewGuid();
        var parentBusinessUnitId = Guid.NewGuid();
        var command = new CreateBusinessUnitCommand(
            "Test Business Unit",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _idEncryption.TryDecrypt(command.ParentBusinessUnitId!).Returns(parentBusinessUnitId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = tenantId,
                }
            );
        _repository
            .GetByIdAsync(parentBusinessUnitId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = parentBusinessUnitId, TenantId = tenantId });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");

        await _repository
            .Received(1)
            .AddAsync(
                Arg.Is<Entity>(e =>
                    e.Name == command.Name
                    && e.LegalEntityId == legalEntityId
                    && e.ParentBusinessUnitId == parentBusinessUnitId
                    && e.TenantId == tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenLegalEntityIdIsMalformed()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateBusinessUnitCommand("Test Business Unit", "not-a-valid-id", null);
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenLegalEntityDoesNotExist()
    {
        // Arrange -- recovery: LegalEntityId was previously assigned with zero existence/tenant
        // check, allowing a reference to any LegalEntity row including another tenant's (the
        // global query filter means a foreign-tenant row and a nonexistent one both resolve to
        // null here, matching the sibling UpdateBusinessUnitCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var legalEntityId = Guid.NewGuid();
        var command = new CreateBusinessUnitCommand(
            "Test Business Unit",
            "encrypted-legal-entity-id",
            null
        );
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

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenParentBusinessUnitDoesNotExist()
    {
        // Arrange -- recovery: ParentBusinessUnitId was previously assigned with zero
        // existence/tenant check, allowing a reference to any BusinessUnit row including another
        // tenant's (the global query filter means a foreign-tenant row and a nonexistent one both
        // resolve to null here, matching the sibling UpdateBusinessUnitCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var legalEntityId = Guid.NewGuid();
        var parentBusinessUnitId = Guid.NewGuid();
        var command = new CreateBusinessUnitCommand(
            "Test Business Unit",
            "encrypted-legal-entity-id",
            "encrypted-parent-id"
        );
        _idEncryption.TryDecrypt(command.LegalEntityId).Returns(legalEntityId);
        _idEncryption.TryDecrypt(command.ParentBusinessUnitId!).Returns(parentBusinessUnitId);
        _legalEntityRepository
            .GetByIdAsync(legalEntityId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.LegalEntity
                {
                    Id = legalEntityId,
                    TenantId = tenantId,
                }
            );
        _repository
            .GetByIdAsync(parentBusinessUnitId, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // P0: a platform Super Admin with no tenant context previously fell through
        // to TenantId = null on the created entity, which BaseDbContext's global
        // tenant filter (TenantId == null OR TenantId == CurrentTenantId) then
        // exposed to -- and made mutable by -- every tenant in the system.
        _currentUser.TenantId.Returns((Guid?)null);

        var command = new CreateBusinessUnitCommand(
            "Test Business Unit",
            "encrypted-legal-entity-id",
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
