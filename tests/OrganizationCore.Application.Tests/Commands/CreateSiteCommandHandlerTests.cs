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

using Entity = OrganizationCore.Domain.Entities.Site;

public sealed class CreateSiteCommandHandlerTests
{
    private readonly ISiteRepository _repository = Substitute.For<ISiteRepository>();
    private readonly IBranchRepository _branchRepository = Substitute.For<IBranchRepository>();
    private readonly IBusinessUnitRepository _businessUnitRepository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly ILegalEntityRepository _legalEntityRepository =
        Substitute.For<ILegalEntityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly CreateSiteCommandHandler _handler;

    public CreateSiteCommandHandlerTests()
    {
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new CreateSiteCommandHandler(
            _repository,
            _branchRepository,
            _businessUnitRepository,
            _legalEntityRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var branchId = Guid.NewGuid();
        var command = new CreateSiteCommand(
            "Test Site",
            "encrypted-branch-id",
            "123 Main St",
            "America/New_York"
        );
        _idEncryption.TryDecrypt(command.BranchId!).Returns(branchId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _branchRepository
            .GetByIdAsync(branchId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.Branch { Id = branchId, TenantId = tenantId }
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
                    && e.BranchId == branchId
                    && e.Address == command.Address
                    && e.TimeZone == command.TimeZone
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
        var command = new CreateSiteCommand(
            "Test Site",
            "not-a-valid-id",
            "123 Main St",
            "America/New_York"
        );
        _idEncryption.TryDecrypt(command.BranchId!).Returns((Guid?)null);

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
        // null here, matching the sibling UpdateSiteCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var branchId = Guid.NewGuid();
        var command = new CreateSiteCommand(
            "Test Site",
            "encrypted-branch-id",
            "123 Main St",
            "America/New_York"
        );
        _idEncryption.TryDecrypt(command.BranchId!).Returns(branchId);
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
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // P0: a platform Super Admin with no tenant context previously fell through
        // to TenantId = null on the created entity, which BaseDbContext's global
        // tenant filter (TenantId == null OR TenantId == CurrentTenantId) then
        // exposed to -- and made mutable by -- every tenant in the system.
        _currentUser.TenantId.Returns((Guid?)null);

        var command = new CreateSiteCommand(
            "Test Site",
            "encrypted-branch-id",
            "123 Main St",
            "America/New_York"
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
