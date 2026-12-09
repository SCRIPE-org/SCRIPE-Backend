using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Search;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.Branch;

public sealed class CreateBranchCommandHandlerTests
{
    private readonly IBranchRepository _repository = Substitute.For<IBranchRepository>();
    private readonly IBusinessUnitRepository _businessUnitRepository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork =
        Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly CreateBranchCommandHandler _handler;

    public CreateBranchCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _handler = new CreateBranchCommandHandler(
            _repository,
            _businessUnitRepository,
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

        var businessUnitId = Guid.NewGuid();
        var command = new CreateBranchCommand(
            "Test Branch",
            "encrypted-business-unit-id",
            "America/New_York"
        );
        _idEncryption.TryDecrypt(command.BusinessUnitId).Returns(businessUnitId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _businessUnitRepository
            .GetByIdAsync(businessUnitId, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationCore.Domain.Entities.BusinessUnit
                {
                    Id = businessUnitId,
                    TenantId = tenantId,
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
                    && e.NormalizedSearchName == "test branch"
                    && e.SearchProfileVersion == MultilingualSearchNormalizer.CurrentProfileVersion
                    && e.BusinessUnitId == businessUnitId
                    && e.TimeZone == command.TimeZone
                    && e.TenantId == tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectBranchNameOutsideSearchNormalizationBounds()
    {
        var result = await _handler.Handle(
            new CreateBranchCommand(
                new string('x', MultilingualSearchNormalizer.MaximumInputLength + 1),
                "business-unit",
                null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenBusinessUnitIdIsMalformed()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateBranchCommand("Test Branch", "not-a-valid-id", "America/New_York");
        _idEncryption.TryDecrypt(command.BusinessUnitId).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenBusinessUnitDoesNotExist()
    {
        // Arrange -- recovery: BusinessUnitId was previously assigned with zero existence/tenant
        // check, allowing a reference to any BusinessUnit row including another tenant's (the
        // global query filter means a foreign-tenant row and a nonexistent one both resolve to
        // null here, matching the sibling UpdateBranchCommandHandler fix, F-19).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var businessUnitId = Guid.NewGuid();
        var command = new CreateBranchCommand(
            "Test Branch",
            "encrypted-business-unit-id",
            "America/New_York"
        );
        _idEncryption.TryDecrypt(command.BusinessUnitId).Returns(businessUnitId);
        _businessUnitRepository
            .GetByIdAsync(businessUnitId, Arg.Any<CancellationToken>())
            .Returns((OrganizationCore.Domain.Entities.BusinessUnit?)null);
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

        var command = new CreateBranchCommand(
            "Test Branch",
            "encrypted-business-unit-id",
            "America/New_York"
        );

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
