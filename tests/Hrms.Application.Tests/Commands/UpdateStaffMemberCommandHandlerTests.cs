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
    private readonly IDistributedLock _linkLocks = Substitute.For<IDistributedLock>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly IJobDefinitionRepository _jobDefinitionRepository =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepository =
        Substitute.For<IJobGradeRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly UpdateStaffMemberCommandHandler _handler;

    public UpdateStaffMemberCommandHandlerTests()
    {
        _currentUser.IsSuperUser.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _linkLocks
            .TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ => (IAsyncDisposable?)Substitute.For<IAsyncDisposable>());
        _handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _userReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver,
            linkLocks: _linkLocks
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
            JobTitle: "Head Coach",
            IsActive: true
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
            JobTitle: "Head Coach",
            IsActive: true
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
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenUserExistsInSameTenant()
    {
        // Arrange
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
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(userId, tenantId, "user1", "admin1@example.com"));
        _userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(userId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { userId });
        _customerAccountReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            "encrypted-user-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.IdentityUserId.Should().Be(userId);
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenCustomerAccountExistsInSameTenant()
    {
        // Arrange — Operational user lookup misses, then the customer account lookup succeeds: the field is
        // ambiguous between the two Identity aggregate types, so both are tried.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("encrypted-customer-account-id").Returns(customerAccountId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _userReader
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>())
            .Returns(new CustomerAccountSummary(customerAccountId, tenantId, "user1", "user1@example.com"));

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            "encrypted-customer-account-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.IdentityUserId.Should().Be(customerAccountId);
        await _userReader.Received(1).GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>());
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserId_WhenBothAccountFamiliesContainSameId()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var sharedId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-shared").Returns(sharedId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _userReader
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(sharedId, tenantId, "same-id", "user@example.com"));
        _customerAccountReader
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccountSummary(sharedId, tenantId, "same-id", "customer@example.com")
            );

        var result = await _handler.Handle(
            new UpdateStaffMemberCommand(
                "enc-id",
                "enc-shared",
                "Layla",
                "Haddad",
                "layla@example.com"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.IdentityUserId.Should().BeNull();
        await _userReader
            .Received(1)
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>());
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserId_WhenReaderReturnsForeignTenantSummary()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-foreign-summary").Returns(identityUserId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _userReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(
                new UserSummary(identityUserId, Guid.NewGuid(), "foreign", "foreign@example.com")
            );
        _customerAccountReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));

        var result = await _handler.Handle(
            new UpdateStaffMemberCommand(
                "enc-id",
                "enc-foreign-summary",
                "Layla",
                "Haddad",
                "layla@example.com"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.IdentityUserId.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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
        _userReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            "encrypted-foreign-id",
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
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
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        existing.IdentityUserId.Should().BeNull();
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserAssignment_WhenStaffMemberHasNoTenant()
    {
        // Arrange — without a tenant, neither typed reader can authorize the assignment.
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
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing.IdentityUserId.Should().BeNull();
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateFullName_AndSyncFirstNameFallback_WhenFullNameIsProvided()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            FirstName = "Legacy",
            LastName = "User",
            FullName = null,
            Email = "legacy.user@academy.eg",
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "legacy.user@academy.eg",
            FullName: "أحمد محمد عبد الرحمن السيد",
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.FullName.Should().Be("أحمد محمد عبد الرحمن السيد");
        existing.FirstName.Should().Be("أحمد محمد عبد الرحمن السيد");
        existing.LastName.Should().Be(string.Empty);
        existing.DisplayName.Should().Be("أحمد محمد عبد الرحمن السيد");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSupportUpdatingToMixedScriptFullName()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            FirstName = "Omar",
            LastName = "Farouk",
            FullName = null,
            Email = "omar.farouk@academy.eg",
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "omar.farouk@academy.eg",
            FullName: "Omar فاروق Farouk",
            JobTitle: "Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.FullName.Should().Be("Omar فاروق Farouk");
        existing.DisplayName.Should().Be("Omar فاروق Farouk");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenStaffMemberBelongsToDifferentTenant()
    {
        // Arrange
        var id = Guid.NewGuid();
        var callerTenantId = Guid.NewGuid();
        var ownerTenantId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = ownerTenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            IsActive = true,
        };

        _currentUser.TenantId.Returns(callerTenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationFailed_WhenAssigningInactivePrimaryDepartment()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var oldDeptId = Guid.NewGuid();
        var inactiveDeptId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            HomeBranchId = branchId,
            PrimaryDepartmentId = oldDeptId,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-inactive-dept").Returns(inactiveDeptId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Main Branch", "MB", true));
        _departmentReader
            .GetByIdAsync(tenantId, inactiveDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(inactiveDeptId, tenantId, "Legacy Dept", branchId, false)
            );

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-inactive-dept",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("inactive department");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowUnrelatedProfileEdit_WhenExistingBranchAndDepartmentAreInactive()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var addDeptId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            Email = "old@academy.eg",
            Phone = "+201000000000",
            HomeBranchId = branchId,
            PrimaryDepartmentId = deptId,
            AdditionalDepartmentIds = [addDeptId],
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-dept").Returns(deptId);
        _idEncryption.TryDecrypt("enc-add-dept").Returns(addDeptId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Deactivated Branch", "DB", false));
        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(deptId, tenantId, "Deactivated Dept", branchId, false));
        _departmentReader
            .GetByIdAsync(tenantId, addDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(addDeptId, tenantId, "Deactivated Add Dept", branchId, false)
            );

        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        var handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _userReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            lifecycleRepo,
            scopeResolver: _scopeResolver
        );

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
            "Layla",
            "Haddad",
            "new@academy.eg",
            Phone: "+201111111111",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-dept",
            AdditionalDepartmentIds: new List<string> { "enc-add-dept" },
            IsActive: true
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.Email.Should().Be("new@academy.eg");
        existing.Phone.Should().Be("+201111111111");
        await lifecycleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<EmploymentLifecycleChange>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRecordDepartmentChangeLifecycle_WhenPrimaryDepartmentChanges()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var oldDeptId = Guid.NewGuid();
        var newDeptId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            HomeBranchId = branchId,
            PrimaryDepartmentId = oldDeptId,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-new-dept").Returns(newDeptId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Main Campus", "MC", true));
        _departmentReader
            .GetByIdAsync(tenantId, oldDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    oldDeptId,
                    tenantId,
                    "Operations",
                    branchId,
                    true,
                    "OPS",
                    "Operations",
                    "العمليات"
                )
            );
        _departmentReader
            .GetByIdAsync(tenantId, newDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    newDeptId,
                    tenantId,
                    "Engineering",
                    branchId,
                    true,
                    "ENG",
                    "Engineering",
                    "الهندسة"
                )
            );

        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        EmploymentLifecycleChange? captured = null;
        await lifecycleRepo.AddAsync(
            Arg.Do<EmploymentLifecycleChange>(c => captured = c),
            Arg.Any<CancellationToken>()
        );

        var handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _userReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            lifecycleRepo,
            scopeResolver: _scopeResolver
        );

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-new-dept",
            AdditionalDepartmentIds: new List<string> { "enc-new-dept" },
            IsActive: true
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.PrimaryDepartmentId.Should().Be(newDeptId);
        existing.AdditionalDepartmentIds.Should().BeEmpty();

        captured.Should().NotBeNull();
        captured!.ChangeType.Should().Be("DepartmentChange");
        captured.Reason.Should().Be("Profile department assignment update");
        captured.PreviousHomeBranchId.Should().Be(branchId);
        captured.NewHomeBranchId.Should().Be(branchId);
        captured.PreviousPrimaryDepartmentId.Should().Be(oldDeptId);
        captured.NewPrimaryDepartmentId.Should().Be(newDeptId);
        captured.PreviousSummary.Should().Be("Branch: Main Campus, Dept: Operations");
        captured.NewSummary.Should().Be("Branch: Main Campus, Dept: Engineering");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRecordTransferLifecycle_WhenHomeBranchChanges()
    {
        // Arrange
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var oldBranchId = Guid.NewGuid();
        var newBranchId = Guid.NewGuid();
        var oldDeptId = Guid.NewGuid();
        var newDeptId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Layla",
            LastName = "Haddad",
            HomeBranchId = oldBranchId,
            PrimaryDepartmentId = oldDeptId,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-new-branch").Returns(newBranchId);
        _idEncryption.TryDecrypt("enc-new-dept").Returns(newDeptId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        _branchReader
            .GetByIdAsync(tenantId, oldBranchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(oldBranchId, tenantId, "Zamalek", "ZM", true));
        _branchReader
            .GetByIdAsync(tenantId, newBranchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(newBranchId, tenantId, "New Cairo", "NC", true));
        _departmentReader
            .GetByIdAsync(tenantId, oldDeptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(oldDeptId, tenantId, "Sales", oldBranchId, true));
        _departmentReader
            .GetByIdAsync(tenantId, newDeptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(newDeptId, tenantId, "Growth", newBranchId, true));

        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        EmploymentLifecycleChange? captured = null;
        await lifecycleRepo.AddAsync(
            Arg.Do<EmploymentLifecycleChange>(c => captured = c),
            Arg.Any<CancellationToken>()
        );

        var handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _userReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            lifecycleRepo,
            scopeResolver: _scopeResolver
        );

        var command = new UpdateStaffMemberCommand(
            "enc-id",
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-new-branch",
            PrimaryDepartmentId: "enc-new-dept",
            IsActive: true
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.ChangeType.Should().Be("Transfer");
        captured.Reason.Should().Be("Profile branch & department update");
        captured.PreviousSummary.Should().Be("Branch: Zamalek, Dept: Sales");
        captured.NewSummary.Should().Be("Branch: New Cairo, Dept: Growth");
    }

    [Fact]
    public async Task Handle_PartialUpdateWithOmittedFields_ShouldPreserveExistingRelationsAndFields()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var primaryDeptId = Guid.NewGuid();
        var extraDeptId = Guid.NewGuid();
        var jobDefId = Guid.NewGuid();
        var jobGradeId = Guid.NewGuid();
        var managerId = Guid.NewGuid();

        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            IdentityUserId = userId,
            FullName = "Nadia Mansour",
            FirstName = "Nadia",
            LastName = "Mansour",
            Email = "nadia@academy.eg",
            Phone = "+201012345678",
            JobTitle = "Senior Coach",
            HomeBranchId = branchId,
            PrimaryDepartmentId = primaryDeptId,
            AdditionalDepartmentIds = [extraDeptId],
            JobDefinitionId = jobDefId,
            JobGradeId = jobGradeId,
            DirectManagerId = managerId,
            IsActive = true,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        var handler = new UpdateStaffMemberCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _userReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            lifecycleRepo,
            scopeResolver: _scopeResolver
        );

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        // Partial update via JSON PUT payload changing ONLY Phone; all other fields omitted from JSON
        var json = """{ "phone": "+201122334455" }""";
        var dto =
            System.Text.Json.JsonSerializer.Deserialize<Hrms.Application.DTOs.UpdateStaffMemberRequest>(
                json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            )!;

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: dto.IdentityUserId,
            FirstName: dto.FirstName,
            LastName: dto.LastName,
            Email: dto.Email,
            Phone: dto.Phone,
            JobTitle: dto.JobTitle,
            EmployeeCode: dto.EmployeeCode,
            HireDate: dto.HireDate,
            HomeBranchId: dto.HomeBranchId,
            PrimaryDepartmentId: dto.PrimaryDepartmentId,
            AdditionalDepartmentIds: dto.AdditionalDepartmentIds,
            JobDefinitionId: dto.JobDefinitionId,
            JobGradeId: dto.JobGradeId,
            DirectManagerId: dto.DirectManagerId,
            IsActive: dto.IsActive,
            FullName: dto.FullName,
            Status: dto.Status,
            ClearFields: dto.ClearFields,
            ProvidedFields: dto.ProvidedFields
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Phone.Should().Be("+201122334455");
        existing.FullName.Should().Be("Nadia Mansour");
        existing.Email.Should().Be("nadia@academy.eg");
        existing.JobTitle.Should().Be("Senior Coach");
        existing.IdentityUserId.Should().Be(userId);
        existing.HomeBranchId.Should().Be(branchId);
        existing.PrimaryDepartmentId.Should().Be(primaryDeptId);
        existing.AdditionalDepartmentIds.Should().ContainSingle().Which.Should().Be(extraDeptId);
        existing.JobDefinitionId.Should().Be(jobDefId);
        existing.JobGradeId.Should().Be(jobGradeId);
        existing.DirectManagerId.Should().Be(managerId);
        await lifecycleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<EmploymentLifecycleChange>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IntentionalClearViaEmptyStringOrClearFields_ShouldClearSpecifiedFieldsOnly()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var gradeId = Guid.NewGuid();

        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FullName = "Tamer Hosny",
            FirstName = "Tamer",
            LastName = "Hosny",
            Email = "tamer@academy.eg",
            Phone = "+201012345678",
            JobTitle = "Analyst",
            HomeBranchId = branchId,
            PrimaryDepartmentId = deptId,
            JobGradeId = gradeId,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "tamer@academy.eg",
            Phone: "",
            PrimaryDepartmentId: "",
            ClearFields: [nameof(UpdateStaffMemberCommand.JobGradeId)],
            ProvidedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                nameof(UpdateStaffMemberCommand.Email),
                nameof(UpdateStaffMemberCommand.Phone),
                nameof(UpdateStaffMemberCommand.PrimaryDepartmentId),
            }
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.Phone.Should().BeNull();
        existing.PrimaryDepartmentId.Should().BeNull();
        existing.JobGradeId.Should().BeNull();
        existing.HomeBranchId.Should().Be(branchId);
        existing.JobTitle.Should().Be("Analyst");
        existing.Email.Should().Be("tamer@academy.eg");
    }

    [Fact]
    public async Task Handle_StaleRowVersion_ShouldReturnConcurrencyConflict()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var modifiedAt = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Salma",
            LastName = "Nour",
            Email = "salma@academy.eg",
            ModifiedAt = modifiedAt,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var staleBytes = BitConverter.GetBytes(modifiedAt.AddMinutes(-5).Ticks);
        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "salma@academy.eg",
            FullName: "Salma Updated"
        )
        {
            RowVersion = staleBytes,
        };

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        existing.FullName.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DuplicateIdentityUserId_ShouldReturnConflict()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Hana",
            LastName = "Adel",
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-user").Returns(userId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new UserSummary(userId, tenantId, "hana", "hana@academy.eg")));
        _userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(userId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { userId });
        _customerAccountReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));
        _repository
            .ExistsByIdentityUserIdAsync(tenantId, userId, id, Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: "enc-user",
            FirstName: "Hana",
            LastName: "Adel",
            Email: "hana@academy.eg"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InactiveDirectManager_ShouldReturnValidationError()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var mgrId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Omar",
            LastName = "Sami",
            IsActive = true,
        };
        var inactiveManager = new Entity
        {
            Id = mgrId,
            TenantId = tenantId,
            FirstName = "Former",
            LastName = "Lead",
            IsActive = false,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-mgr").Returns(mgrId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _repository.GetByIdAsync(mgrId, Arg.Any<CancellationToken>()).Returns(inactiveManager);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: "Omar",
            LastName: "Sami",
            Email: "omar@academy.eg",
            DirectManagerId: "enc-mgr"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_OutOfScopeDirectManagerBranch_ShouldReturnForbidden()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var mgrId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            FirstName = "Omar",
            LastName = "Sami",
            IsActive = true,
        };
        var foreignManager = new Entity
        {
            Id = mgrId,
            TenantId = tenantId,
            FirstName = "Other",
            LastName = "Lead",
            HomeBranchId = foreignBranchId,
            IsActive = true,
        };

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("enc-mgr").Returns(mgrId);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _repository.GetByIdAsync(mgrId, Arg.Any<CancellationToken>()).Returns(foreignManager);
        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                foreignBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-id",
            IdentityUserId: null,
            FirstName: "Omar",
            LastName: "Sami",
            Email: "omar@academy.eg",
            DirectManagerId: "enc-mgr"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
