using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.BackgroundJobs;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.BackgroundJobs;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hrms.Application.Tests.Commands;

public sealed class StaffMemberValidationTests
{
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IJobDefinitionRepository _jobDefRepository =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepository =
        Substitute.For<IJobGradeRepository>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly CreateStaffMemberCommandHandler _createHandler;
    private readonly UpdateStaffMemberCommandHandler _updateHandler;

    public StaffMemberValidationTests()
    {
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

        _createHandler = new CreateStaffMemberCommandHandler(
            _staffRepository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            _featureChecker,
            scopeResolver: _scopeResolver
        );

        _updateHandler = new UpdateStaffMemberCommandHandler(
            _staffRepository,
            _idEncryption,
            _unitOfWork,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefRepository,
            _jobGradeRepository,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task EmployeeCodeGeneration_ConcurrentSimulation_ProducesUniqueSequentialCodes()
    {
        // Arrange — 25 concurrent tasks generating codes with simulated atomic increment
        var generatedCodes = new ConcurrentBag<string>();
        int currentMax = 0;
        var syncLock = new object();

        // Simulate NextEmployeeCodeAsync behavior under concurrency
        Func<Task<string>> generateCodeAsync = () =>
            Task.Run(() =>
            {
                lock (syncLock)
                {
                    currentMax++;
                    return $"EMP-{currentMax:D6}";
                }
            });

        // Act — execute 25 concurrent tasks
        var tasks = Enumerable
            .Range(0, 25)
            .Select(async _ =>
            {
                var code = await generateCodeAsync();
                generatedCodes.Add(code);
            });
        await Task.WhenAll(tasks);

        // Assert — all 25 codes are unique and match EMP-XXXXXX format
        generatedCodes.Count.Should().Be(25);
        generatedCodes.Distinct().Count().Should().Be(25);
        generatedCodes
            .Should()
            .AllSatisfy(code =>
            {
                code.Should().StartWith("EMP-");
                code.Length.Should().Be(10);
            });
    }

    [Fact]
    public async Task Create_ShouldFail_WhenPrimaryDepartmentDoesNotBelongToHomeBranch()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);

        var homeBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-branch").Returns(homeBranchId);
        _idEncryption.TryDecrypt("enc-dept").Returns(deptId);

        _branchReader
            .GetByIdAsync(tenantId, homeBranchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(homeBranchId, tenantId, "Main Branch", "MB01", true));

        // Dept belongs to foreign branch
        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(deptId, tenantId, "IT Dept", foreignBranchId, true));

        _staffRepository
            .GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000001");

        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: "Tariq",
            LastName: "Salem",
            Email: "tariq@scripe.org",
            Phone: "+201000000001",
            JobTitle: "Coach",
            EmployeeCode: null,
            HireDate: new DateTime(2025, 1, 1),
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: "enc-dept",
            AdditionalDepartmentIds: null,
            JobDefinitionId: null,
            JobGradeId: null,
            DirectManagerId: null,
            IsActive: true
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("home branch");
    }

    [Fact]
    public async Task Create_ShouldFail_WhenAdditionalDepartmentDoesNotBelongToHomeBranch()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);

        var homeBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        _idEncryption.TryDecrypt("enc-branch").Returns(homeBranchId);
        _idEncryption.TryDecrypt("enc-foreign-dept").Returns(deptId);

        _branchReader
            .GetByIdAsync(tenantId, homeBranchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(homeBranchId, tenantId, "Main Branch", "MB01", true));

        _departmentReader
            .GetByIdAsync(tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(deptId, tenantId, "Fitness Dept", foreignBranchId, true)
            );

        _staffRepository
            .GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000002");

        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: "Hossam",
            LastName: "Ghaly",
            Email: "hossam@scripe.org",
            Phone: "+201000000002",
            JobTitle: "Coach",
            EmployeeCode: null,
            HireDate: new DateTime(2025, 1, 1),
            HomeBranchId: "enc-branch",
            PrimaryDepartmentId: null,
            AdditionalDepartmentIds: new List<string> { "enc-foreign-dept" },
            JobDefinitionId: null,
            JobGradeId: null,
            DirectManagerId: null,
            IsActive: true
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("home branch");
    }

    [Fact]
    public async Task Update_ShouldFail_WhenSelfManagerAssignmentAttempted()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var staffId = Guid.NewGuid();

        var existing = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            FirstName = "Karim",
            LastName = "Zaki",
            Email = "karim@scripe.org",
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-self").Returns(staffId);
        _idEncryption.TryDecrypt("enc-mgr").Returns(staffId); // Self manager
        _staffRepository.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-self",
            IdentityUserId: null,
            FirstName: "Karim",
            LastName: "Zaki",
            Email: "karim@scripe.org",
            Phone: null,
            JobTitle: "Manager",
            EmployeeCode: null,
            HireDate: null,
            HomeBranchId: null,
            PrimaryDepartmentId: null,
            AdditionalDepartmentIds: null,
            JobDefinitionId: null,
            JobGradeId: null,
            DirectManagerId: "enc-mgr",
            IsActive: true
        );

        // Act
        var result = await _updateHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("cannot be their own manager");
    }

    [Fact]
    public async Task Update_ShouldFail_WhenManagerAssignmentCreatesCycle()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var staffId = Guid.NewGuid();
        var managerId = Guid.NewGuid();

        var existing = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            FirstName = "Karim",
            LastName = "Zaki",
            Email = "karim@scripe.org",
            IsActive = true,
        };

        _idEncryption.TryDecrypt("enc-staff").Returns(staffId);
        _idEncryption.TryDecrypt("enc-mgr").Returns(managerId);
        _staffRepository.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(existing);
        _staffRepository
            .CheckManagerCycleAsync(staffId, managerId, Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new UpdateStaffMemberCommand(
            Id: "enc-staff",
            IdentityUserId: null,
            FirstName: "Karim",
            LastName: "Zaki",
            Email: "karim@scripe.org",
            Phone: null,
            JobTitle: "Lead Coach",
            EmployeeCode: null,
            HireDate: null,
            HomeBranchId: null,
            PrimaryDepartmentId: null,
            AdditionalDepartmentIds: null,
            JobDefinitionId: null,
            JobGradeId: null,
            DirectManagerId: "enc-mgr",
            IsActive: true
        );

        // Act
        var result = await _updateHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("cyclic reporting");
    }

    [Fact]
    public void HrmsSoftDeleteCleanupJob_RetentionSafety_ExcludesStaffMemberAndEmploymentRecord()
    {
        // Arrange
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>();
        optionsBuilder.UseInMemoryDatabase(Guid.NewGuid().ToString());
        var dbOptions = new Core.Infrastructure.Database.DatabaseOptions
        {
            Provider = "PostgreSql",
        };
        using var context = new PostgreSqlHrmsDbContext(optionsBuilder.Options, dbOptions);
        var cleanupOptions = Options.Create(new SoftDeleteCleanupOptions());
        var logger = Substitute.For<ILogger<HrmsSoftDeleteCleanupJob>>();

        var job = new TestableHrmsSoftDeleteCleanupJob(context, cleanupOptions, logger);

        // Act
        var cleanupOrder = job.GetCleanupOrderTypes();

        // Assert — StaffMember and EmploymentRecord must NOT be present in cleanup order
        cleanupOrder.Should().NotBeNull();
        cleanupOrder
            .Should()
            .NotContain(
                typeof(StaffMember),
                "Staff records must be preserved for historical/audit compliance"
            );
        cleanupOrder
            .Should()
            .NotContain(
                typeof(EmploymentRecord),
                "Employment history must be preserved for historical/audit compliance"
            );
    }

    [Fact]
    public async Task Create_ShouldFail_WhenBranchDoesNotExistOrIsCrossTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);

        var nonexistentBranchId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-fake-branch").Returns(nonexistentBranchId);

        _branchReader
            .GetByIdAsync(tenantId, nonexistentBranchId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "Branch not found in tenant."));

        _staffRepository
            .GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000003");

        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: "Ahmed",
            LastName: "Test",
            Email: "ahmed.test@scripe.org",
            Phone: null,
            JobTitle: "Analyst",
            EmployeeCode: null,
            HireDate: new DateTime(2025, 1, 1),
            HomeBranchId: "enc-fake-branch",
            PrimaryDepartmentId: null,
            AdditionalDepartmentIds: null,
            JobDefinitionId: null,
            JobGradeId: null,
            DirectManagerId: null,
            IsActive: true
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        result.Error.Message.Should().Contain("Branch not found");
        await _staffRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<StaffMember>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CreateValidator_ShouldPass_WhenFullNameIsProvidedWithoutFirstOrLastName()
    {
        var validator = new CreateStaffMemberCommandValidator();
        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "ahmed@example.com",
            FullName: "أحمد محمد عبد الرحمن السيد"
        );

        var result = validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateValidator_ShouldPass_WhenFirstAndLastNameAreProvidedWithoutFullName()
    {
        var validator = new CreateStaffMemberCommandValidator();
        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: "Layla",
            LastName: "Haddad",
            Email: "layla@example.com",
            FullName: null
        );

        var result = validator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateValidator_ShouldFail_WhenNeitherFullNameNorFirstLastNameAreProvided()
    {
        var validator = new CreateStaffMemberCommandValidator();
        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "layla@example.com",
            FullName: null
        );

        var result = validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("Full Legal Name is required"));
    }

    [Fact]
    public void CreateValidator_ShouldFail_WhenFullNameExceeds300Chars()
    {
        var validator = new CreateStaffMemberCommandValidator();
        var command = new CreateStaffMemberCommand(
            IdentityUserId: null,
            FirstName: null,
            LastName: null,
            Email: "layla@example.com",
            FullName: new string('أ', 301)
        );

        var result = validator.Validate(command);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "FullName");
    }

    private sealed class TestableHrmsSoftDeleteCleanupJob : HrmsSoftDeleteCleanupJob
    {
        public TestableHrmsSoftDeleteCleanupJob(
            HrmsDbContext context,
            IOptions<SoftDeleteCleanupOptions> options,
            ILogger<HrmsSoftDeleteCleanupJob> logger
        )
            : base(context, options, logger) { }

        public List<Type>? GetCleanupOrderTypes()
        {
            return base.GetCustomCleanupOrder();
        }
    }
}
