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

public sealed class CreateDepartmentCommandHandlerTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateDepartmentCommandHandler _handler;

    public CreateDepartmentCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _handler = new CreateDepartmentCommandHandler(
            _repository,
            _branchRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var branchId = Guid.NewGuid();
        var parentDepartmentId = Guid.NewGuid();
        var command = new CreateDepartmentCommand(
            "Test Department",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _idEncryption.TryDecrypt(command.ParentDepartmentId!).Returns(parentDepartmentId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(new OrganizationCore.Domain.Entities.Branch { Id = branchId });
        _repository
            .GetByIdAsync(parentDepartmentId, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = parentDepartmentId });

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
                    && e.BranchId == branchId
                    && e.ParentDepartmentId == parentDepartmentId
                    && e.TenantId == tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenBranchIdIsMalformed()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateDepartmentCommand("Test Department", "not-a-valid-id", null);
        _idEncryption.TryDecrypt(command.BranchId).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenBranchDoesNotExist()
    {
        // Arrange -- recovery: BranchId was previously assigned with zero existence/tenant
        // check, allowing a reference to any Branch row including another tenant's (the
        // global query filter means a foreign-tenant row and a nonexistent one both resolve to
        // null here, matching the sibling UpdateDepartmentCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var branchId = Guid.NewGuid();
        var command = new CreateDepartmentCommand("Test Department", "encrypted-branch-id", null);
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.Branch?)null);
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
    public async Task Handle_ShouldReturnNotFound_WhenParentDepartmentDoesNotExist()
    {
        // Arrange -- recovery: ParentDepartmentId was previously assigned with zero
        // existence/tenant check, allowing a reference to any Department row including another
        // tenant's (the global query filter means a foreign-tenant row and a nonexistent one both
        // resolve to null here, matching the sibling UpdateDepartmentCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var branchId = Guid.NewGuid();
        var parentDepartmentId = Guid.NewGuid();
        var command = new CreateDepartmentCommand(
            "Test Department",
            "encrypted-branch-id",
            "encrypted-parent-id"
        );
        _idEncryption.TryDecrypt(command.BranchId).Returns(branchId);
        _idEncryption.TryDecrypt(command.ParentDepartmentId!).Returns(parentDepartmentId);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(new OrganizationCore.Domain.Entities.Branch { Id = branchId });
        _repository
            .GetByIdAsync(parentDepartmentId, Arg.Any<CancellationToken>())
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

        var command = new CreateDepartmentCommand("Test Department", "encrypted-branch-id", null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);

        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
