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

public sealed class CreateTeamCommandHandlerTests
{
    private readonly ITeamRepository _repository = Substitute.For<ITeamRepository>();
    private readonly IDepartmentRepository _departmentRepository =
        Substitute.For<IDepartmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly CreateTeamCommandHandler _handler;

    public CreateTeamCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _handler = new CreateTeamCommandHandler(
            _repository,
            _departmentRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _featureChecker,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var departmentId = Guid.NewGuid();
        var command = new CreateTeamCommand("Test Team", "encrypted-department-id");
        _idEncryption.TryDecrypt(command.DepartmentId).Returns(departmentId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _departmentRepository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Department
                {
                    Id = departmentId,
                    TenantId = tenantId,
                    BranchId = Guid.NewGuid(),
                }
            );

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
                    && e.DepartmentId == departmentId
                    && e.TenantId == tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenDepartmentIdIsMalformed()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateTeamCommand("Test Team", "not-a-valid-id");
        _idEncryption.TryDecrypt(command.DepartmentId).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDepartmentDoesNotExist()
    {
        // Arrange -- recovery: DepartmentId was previously assigned with zero existence/tenant
        // check, allowing a reference to any Department row including another tenant's (the
        // global query filter means a foreign-tenant row and a nonexistent one both resolve to
        // null here, matching the sibling UpdateTeamCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var departmentId = Guid.NewGuid();
        var command = new CreateTeamCommand("Test Team", "encrypted-department-id");
        _idEncryption.TryDecrypt(command.DepartmentId).Returns(departmentId);
        _departmentRepository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.Department?)null);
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

        var command = new CreateTeamCommand("Test Team", "encrypted-department-id");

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
