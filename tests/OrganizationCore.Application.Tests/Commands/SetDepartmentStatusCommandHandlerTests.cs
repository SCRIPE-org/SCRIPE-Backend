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

public sealed class SetDepartmentStatusCommandHandlerTests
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
    private readonly SetDepartmentStatusCommandHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public SetDepartmentStatusCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_ownTenantId);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new SetDepartmentStatusCommandHandler(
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
    public async Task Handle_ShouldDeactivateDepartment_WhenActiveAndAuthorized()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = Guid.NewGuid(),
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(departmentId);
        _repository.GetByIdAsync(departmentId, Arg.Any<CancellationToken>()).Returns(entity);

        var result = await _handler.Handle(
            new SetDepartmentStatusCommand("enc-id", false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        entity.IsActive.Should().BeFalse();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldActivateDepartment_WhenBranchAndParentAreActive()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            ParentDepartmentId = parentId,
            IsActive = false,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(departmentId);
        _repository.GetByIdAsync(departmentId, Arg.Any<CancellationToken>()).Returns(entity);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _repository
            .GetByIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Entity
                {
                    Id = parentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                    IsActive = true,
                }
            );

        var result = await _handler.Handle(
            new SetDepartmentStatusCommand("enc-id", true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        entity.IsActive.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenActivatingUnderInactiveBranch()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            IsActive = false,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(departmentId);
        _repository.GetByIdAsync(departmentId, Arg.Any<CancellationToken>()).Returns(entity);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = false,
                }
            );

        var result = await _handler.Handle(
            new SetDepartmentStatusCommand("enc-id", true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        entity.IsActive.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenActivatingUnderInactiveParentDepartment()
    {
        var departmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = departmentId,
            TenantId = _ownTenantId,
            BranchId = branchId,
            ParentDepartmentId = parentId,
            IsActive = false,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(departmentId);
        _repository.GetByIdAsync(departmentId, Arg.Any<CancellationToken>()).Returns(entity);
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new Branch
                {
                    Id = branchId,
                    TenantId = _ownTenantId,
                    IsActive = true,
                }
            );
        _repository
            .GetByIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Entity
                {
                    Id = parentId,
                    TenantId = _ownTenantId,
                    BranchId = branchId,
                    IsActive = false,
                }
            );

        var result = await _handler.Handle(
            new SetDepartmentStatusCommand("enc-id", true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        entity.IsActive.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenEntityBelongsToDifferentTenant()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Entity
        {
            Id = departmentId,
            TenantId = Guid.NewGuid(),
            BranchId = Guid.NewGuid(),
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(departmentId);
        _repository.GetByIdAsync(departmentId, Arg.Any<CancellationToken>()).Returns(entity);

        var result = await _handler.Handle(
            new SetDepartmentStatusCommand("enc-id", false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
