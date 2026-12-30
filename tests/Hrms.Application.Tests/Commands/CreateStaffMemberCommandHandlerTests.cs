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

public sealed class CreateStaffMemberCommandHandlerTests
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
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly CreateStaffMemberCommandHandler _handler;

    public CreateStaffMemberCommandHandlerTests()
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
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
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _repository
            .GetNextEmployeeCodeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns("EMP-000001");

        _linkLocks
            .TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ => (IAsyncDisposable?)Substitute.For<IAsyncDisposable>());
        _handler = new CreateStaffMemberCommandHandler(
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
            _featureChecker,
            scopeResolver: _scopeResolver,
            linkLocks: _linkLocks
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-id");

        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantId_FromCurrentUser()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla.haddad@academy.eg",
            JobTitle: "Head Coach",
            IsActive: true
        );

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_RefusesContendedLinkBeforeCheckingOrSavingStaff()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("link").Returns(userId);
        _linkLocks
            .TryAcquireAsync(
                $"hrms:staff-link:{tenantId:N}:{userId:N}",
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((IAsyncDisposable?)null);
        var result = await _handler.Handle(
            new CreateStaffMemberCommand(
                "link",
                "Test",
                "User",
                "test@example.invalid",
                JobTitle: "Coach",
                IsActive: true
            ),
            default
        );
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_StaffLinkLeaseFollowsTransactionOwnership(bool ambient)
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("link").Returns(userId);
        var handle = Substitute.For<IAsyncDisposable>();
        _linkLocks
            .TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle);
        _unitOfWork.HasActiveTransaction.Returns(ambient);
        _unitOfWork.TryDeferDisposalUntilTransactionEnd(handle).Returns(ambient);
        _userReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "missing"));
        _customerAccountReader
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "missing"));
        var result = await _handler.Handle(
            new CreateStaffMemberCommand(
                "link",
                "Test",
                "User",
                "test@example.invalid",
                JobTitle: "Coach",
                IsActive: true
            ),
            default
        );
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _unitOfWork.Received(ambient ? 1 : 0).TryDeferDisposalUntilTransactionEnd(handle);
        await handle.Received(ambient ? 0 : 1).DisposeAsync();
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenUserExistsInCallersTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("encrypted-user-id").Returns(userId);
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

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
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
        captured.Should().NotBeNull();
        captured!.IdentityUserId.Should().Be(userId);
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAssignIdentityUserId_WhenCustomerAccountExistsInCallersTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("encrypted-customer-account-id").Returns(customerAccountId);
        _userReader
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>())
            .Returns(new CustomerAccountSummary(customerAccountId, tenantId, "user1", "user1@example.com"));

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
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
        captured.Should().NotBeNull();
        captured!.IdentityUserId.Should().Be(customerAccountId);
        await _userReader.Received(1).GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>());
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, customerAccountId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserId_WhenBothAccountFamiliesContainSameId()
    {
        var tenantId = Guid.NewGuid();
        var sharedId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-shared-id").Returns(sharedId);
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
            new CreateStaffMemberCommand(
                "encrypted-shared-id",
                "Layla",
                "Haddad",
                "layla.haddad@academy.eg",
                JobTitle: "Head Coach",
                IsActive: true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _userReader
            .Received(1)
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>());
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, sharedId, Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserId_WhenReaderReturnsForeignTenantSummary()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-foreign-summary").Returns(identityUserId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _userReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(
                new UserSummary(identityUserId, foreignTenantId, "foreign", "foreign@example.com")
            );
        _customerAccountReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));

        var result = await _handler.Handle(
            new CreateStaffMemberCommand(
                "encrypted-foreign-summary",
                "Layla",
                "Haddad",
                "layla.haddad@academy.eg",
                JobTitle: "Head Coach",
                IsActive: true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenIdentityUserAlreadyHasActiveStaffProfile()
    {
        var tenantId = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-user-id").Returns(identityUserId);
        _userReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(identityUserId, tenantId, "user", "user@example.com"));
        _userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(identityUserId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { identityUserId });
        _customerAccountReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));
        _repository
            .ExistsByIdentityUserIdAsync(
                tenantId,
                identityUserId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var result = await _handler.Handle(
            new CreateStaffMemberCommand(
                "encrypted-user-id",
                "Layla",
                "Haddad",
                "layla.haddad@academy.eg",
                JobTitle: "Head Coach",
                IsActive: true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository
            .Received(1)
            .ExistsByIdentityUserIdAsync(
                tenantId,
                identityUserId,
                null,
                Arg.Any<CancellationToken>()
            );
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectIdentityUserId_WhenUserIsNotOperationallyEligible()
    {
        var tenantId = Guid.NewGuid();
        var identityUserId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-inactive-user").Returns(identityUserId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _userReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(new UserSummary(identityUserId, tenantId, "inactive", "inactive@example.com"));
        _userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(identityUserId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid>());
        _customerAccountReader
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Not found."));

        var result = await _handler.Handle(
            new CreateStaffMemberCommand(
                "encrypted-inactive-user",
                "Layla",
                "Haddad",
                "layla.haddad@academy.eg",
                JobTitle: "Head Coach",
                IsActive: true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _customerAccountReader
            .Received(1)
            .GetByIdAsync(tenantId, identityUserId, Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdentityUserIdIsForeignTenantOrNonExistent()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-foreign-id").Returns(foreignId);
        _userReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _customerAccountReader
            .GetByIdAsync(tenantId, foreignId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreateStaffMemberCommand(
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
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdentityUserIdIsMalformed()
    {
        // Arrange
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);

        var command = new CreateStaffMemberCommand(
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
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // Arrange
        var identityUserId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-identity-id").Returns(identityUserId);

        var command = new CreateStaffMemberCommand(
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
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _userReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPersistFullName_AndSetFirstNameFallback_WhenFullNameIsProvided()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "ahmed.sayed@academy.eg",
            FullName: "أحمد محمد عبد الرحمن السيد",
            JobTitle: "Senior Coach",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.FullName.Should().Be("أحمد محمد عبد الرحمن السيد");
        captured.FirstName.Should().Be("أحمد محمد عبد الرحمن السيد");
        captured.LastName.Should().Be(string.Empty);
        captured.DisplayName.Should().Be("أحمد محمد عبد الرحمن السيد");
    }

    [Fact]
    public async Task Handle_ShouldSupportLongArabicFullName()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        const string longArabicName = "محمد أحمد عبد الرحمن إبراهيم محمود مصطفى الشريف";
        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "long.arabic@academy.eg",
            FullName: longArabicName,
            JobTitle: "Lead Specialist",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.FullName.Should().Be(longArabicName);
        captured.DisplayName.Should().Be(longArabicName);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationFailed_WhenHomeBranchIsInactive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-inactive-branch").Returns(branchId);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Closed Branch", "CB", false));

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-inactive-branch",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("inactive branch");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationFailed_WhenPrimaryDepartmentIsInactive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-inactive-dept").Returns(deptId);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Main Branch", "MB", true));
        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    tenantId,
                    "Archived Dept",
                    branchId,
                    false,
                    "ARC",
                    "Archived Dept",
                    "قسم مؤرشف"
                )
            );

        var command = new CreateStaffMemberCommand(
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
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationFailed_WhenAdditionalDepartmentIsInactive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var primaryDeptId = Guid.NewGuid();
        var additionalDeptId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-primary-dept").Returns(primaryDeptId);
        _idEncryption.TryDecrypt("enc-inactive-add-dept").Returns(additionalDeptId);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Main Branch", "MB", true));
        _departmentReader
            .GetByIdAsync(tenantId, primaryDeptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(primaryDeptId, tenantId, "Coaching", branchId, true));
        _departmentReader
            .GetByIdAsync(tenantId, additionalDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(additionalDeptId, tenantId, "Inactive Ops", branchId, false)
            );

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-primary-dept",
            AdditionalDepartmentIds: new List<string> { "enc-inactive-add-dept" },
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("inactive additional department");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDepartmentBelongsToForeignTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var foreignDeptId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-foreign-dept").Returns(foreignDeptId);
        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Main Branch", "MB", true));
        _departmentReader
            .GetByIdAsync(tenantId, foreignDeptId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant."));

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-foreign-dept",
            IsActive: true
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipDuplicatePrimaryDepartment_AndPopulateHireSummaryWithNames()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var primaryDeptId = Guid.NewGuid();
        var extraDeptId = Guid.NewGuid();
        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();

        var handler = new CreateStaffMemberCommandHandler(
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
            _featureChecker,
            lifecycleRepo,
            scopeResolver: _scopeResolver
        );

        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-primary").Returns(primaryDeptId);
        _idEncryption.TryDecrypt("enc-extra").Returns(extraDeptId);

        _branchReader
            .GetByIdAsync(tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, tenantId, "Maadi Campus", "MC", true));
        _departmentReader
            .GetByIdAsync(tenantId, primaryDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    primaryDeptId,
                    tenantId,
                    "Engineering",
                    branchId,
                    true,
                    "ENG",
                    "Engineering",
                    "الهندسة"
                )
            );
        _departmentReader
            .GetByIdAsync(tenantId, extraDeptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    extraDeptId,
                    tenantId,
                    "Product",
                    branchId,
                    true,
                    "PRD",
                    "Product",
                    "المنتج"
                )
            );

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        EmploymentLifecycleChange? capturedChange = null;
        await lifecycleRepo.AddAsync(
            Arg.Do<EmploymentLifecycleChange>(c => capturedChange = c),
            Arg.Any<CancellationToken>()
        );

        var command = new CreateStaffMemberCommand(
            null,
            "Layla",
            "Haddad",
            "layla@academy.eg",
            JobTitle: "Lead Engineer",
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-primary",
            AdditionalDepartmentIds: new List<string> { "enc-primary", "enc-extra" },
            IsActive: true
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.AdditionalDepartmentIds.Should().ContainSingle().Which.Should().Be(extraDeptId);

        capturedChange.Should().NotBeNull();
        capturedChange!.ChangeType.Should().Be("Hire");
        capturedChange.NewSummary.Should().Contain("Branch: Maadi Campus");
        capturedChange.NewSummary.Should().Contain("Dept: Engineering");
    }
}
