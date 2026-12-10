using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Commands;

public sealed class EmploymentLifecycleCommandTests
{
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository =
        Substitute.For<IEmploymentLifecycleChangeRepository>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly IJobDefinitionRepository _jobDefRepo =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepo = Substitute.For<IJobGradeRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly SecureIdMapper _ids;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly StaffMember _staffMember;

    public EmploymentLifecycleCommandTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption.TryDecrypt("enc-staff-id").Returns(_staffId);
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));

        _staffMember = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Karim",
            LastName = "Hassan",
            EmployeeCode = "EMP-00100",
            JobTitle = "Junior Coach",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(_staffMember);
    }

    [Fact]
    public async Task Transfer_ShouldSucceed_AndRecordLifecycleChange()
    {
        // Arrange
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-dept").Returns(deptId);

        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(
                Result<BranchSummary>.Success(
                    new BranchSummary(branchId, _tenantId, "Cairo West Branch", "CWB", true)
                )
            );

        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                Result<DepartmentSummary>.Success(
                    new DepartmentSummary(deptId, _tenantId, "Coaching", branchId, true)
                )
            );

        var handler = new TransferEmployeeCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _branchReader,
            _departmentReader,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new TransferEmployeeCommand(
            "enc-staff-id",
            "enc-branch",
            "enc-dept",
            null,
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            "Operational Relocation",
            "Transferred to Cairo West."
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _staffMember.HomeBranchId.Should().Be(branchId);
        _staffMember.PrimaryDepartmentId.Should().Be(deptId);

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(c =>
                    c.StaffMemberId == _staffId
                    && c.ChangeType == "Transfer"
                    && c.NewHomeBranchId == branchId
                    && c.NewPrimaryDepartmentId == deptId
                    && c.Reason == "Operational Relocation"
                    && c.PreviousSummary == "Branch: None, Dept: None"
                    && c.NewSummary == "Branch: Cairo West Branch, Dept: Coaching"
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transfer_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // Arrange
        _currentUser.TenantId.Returns((Guid?)null);

        var handler = new TransferEmployeeCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _branchReader,
            _departmentReader,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new TransferEmployeeCommand(
            "enc-staff-id",
            "enc-branch",
            "enc-dept",
            null,
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            "Transfer",
            null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transfer_ShouldFail_WhenDepartmentBelongsToDifferentBranch()
    {
        // Arrange
        var branchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _idEncryption.TryDecrypt("enc-dept").Returns(deptId);

        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(
                Result<BranchSummary>.Success(
                    new BranchSummary(branchId, _tenantId, "Branch A", "BA", true)
                )
            );

        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                Result<DepartmentSummary>.Success(
                    new DepartmentSummary(deptId, _tenantId, "Foreign Dept", foreignBranchId, true)
                )
            );

        var handler = new TransferEmployeeCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _branchReader,
            _departmentReader,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new TransferEmployeeCommand(
            "enc-staff-id",
            "enc-branch",
            "enc-dept",
            null,
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            "Transfer",
            null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result
            .Error.Message.Should()
            .Contain("Primary department must belong to the specified home branch.");
    }

    [Fact]
    public async Task ChangeJob_ShouldSucceed_AndDetectPromotion()
    {
        // Arrange
        var oldJobDefId = Guid.NewGuid();
        var oldJobGradeId = Guid.NewGuid();
        var newJobDefId = Guid.NewGuid();
        var newJobGradeId = Guid.NewGuid();

        _staffMember.JobDefinitionId = oldJobDefId;
        _staffMember.JobGradeId = oldJobGradeId;

        _idEncryption.TryDecrypt("enc-new-jobdef").Returns(newJobDefId);
        _idEncryption.TryDecrypt("enc-new-grade").Returns(newJobGradeId);

        _jobGradeRepo
            .GetByIdAsync(oldJobGradeId, Arg.Any<CancellationToken>())
            .Returns(
                new JobGrade
                {
                    Id = oldJobGradeId,
                    TenantId = _tenantId,
                    SortOrder = 1,
                    Code = "G1",
                    Label = "Grade 1",
                }
            );

        _jobGradeRepo
            .GetByIdAsync(newJobGradeId, Arg.Any<CancellationToken>())
            .Returns(
                new JobGrade
                {
                    Id = newJobGradeId,
                    TenantId = _tenantId,
                    SortOrder = 3,
                    Code = "G3",
                    Label = "Grade 3",
                }
            );

        _jobDefRepo
            .GetByIdAsync(newJobDefId, Arg.Any<CancellationToken>())
            .Returns(
                new JobDefinition
                {
                    Id = newJobDefId,
                    TenantId = _tenantId,
                    Title = "Senior Coach",
                    Code = "COACH-SR",
                }
            );

        var handler = new ChangeEmployeeJobCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _jobDefRepo,
            _jobGradeRepo,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new ChangeEmployeeJobCommand(
            "enc-staff-id",
            "enc-new-jobdef",
            "enc-new-grade",
            "Senior Coach",
            new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            true,
            "Annual Promotion",
            "Promoted to Senior Coach."
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _staffMember.JobTitle.Should().Be("Senior Coach");
        _staffMember.JobDefinitionId.Should().Be(newJobDefId);
        _staffMember.JobGradeId.Should().Be(newJobGradeId);

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(c =>
                    c.StaffMemberId == _staffId
                    && c.ChangeType == "Promotion"
                    && c.NewJobDefinitionId == newJobDefId
                    && c.NewJobGradeId == newJobGradeId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ChangeManager_ShouldFail_WhenCandidateIsSelf()
    {
        // Arrange
        _idEncryption.TryDecrypt("enc-self").Returns(_staffId);

        var handler = new ChangeEmployeeManagerCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new ChangeEmployeeManagerCommand(
            "enc-staff-id",
            "enc-self",
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            "Reorganization",
            null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Contain("own manager");
    }

    [Fact]
    public async Task ChangeManager_ShouldFail_WhenCycleDetected()
    {
        // Arrange
        var managerId = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-mgr").Returns(managerId);

        var manager = new StaffMember
        {
            Id = managerId,
            TenantId = _tenantId,
            FirstName = "Omar",
            LastName = "Sherif",
            IsActive = true,
        };

        _staffRepository.GetByIdAsync(managerId, Arg.Any<CancellationToken>()).Returns(manager);
        _staffRepository
            .CheckManagerCycleAsync(_staffId, managerId, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new ChangeEmployeeManagerCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var command = new ChangeEmployeeManagerCommand(
            "enc-staff-id",
            "enc-mgr",
            new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            "Reorganization",
            null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Contain("cyclic reporting relationship");
    }

    [Fact]
    public async Task EvaluateProbation_ShouldUpdateOutcome_AndExtendPeriodWhenRequested()
    {
        // Arrange
        _staffMember.ProbationStartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _staffMember.ProbationEndDate = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        var handler = new EvaluateProbationCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var extendedDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var command = new EvaluateProbationCommand(
            "enc-staff-id",
            "Extended",
            extendedDate,
            "Needs further evaluation in tactical match setups."
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _staffMember.ProbationOutcome.Should().Be("Extended");
        _staffMember.ProbationEndDate.Should().Be(extendedDate);

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(c =>
                    c.StaffMemberId == _staffId
                    && c.ChangeType == "ProbationEvaluation"
                    && c.Reason == "Outcome: Extended"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task TerminateEmployment_ShouldDeactivateStaff_AndSetEndDate()
    {
        // Arrange
        var handler = new TerminateEmploymentCommandHandler(
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var endDate = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var command = new TerminateEmploymentCommand(
            "enc-staff-id",
            endDate,
            "Resignation",
            "Accepted role at international federation."
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _staffMember.IsActive.Should().BeFalse();
        _staffMember.EndDate.Should().Be(endDate);
        _staffMember.TerminationReason.Should().Be("Resignation");
        _staffMember.TerminationNotes.Should().Be("Accepted role at international federation.");
        _staffMember.Status.Should().Be("Ended");

        await _lifecycleRepository
            .Received(1)
            .AddAsync(
                Arg.Is<EmploymentLifecycleChange>(c =>
                    c.StaffMemberId == _staffId
                    && c.ChangeType == "Termination"
                    && c.NewEndDate == endDate
                    && c.Reason == "Resignation"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetStaffMemberHistory_ShouldReturnChronologicalChanges()
    {
        // Arrange
        var changes = new List<EmploymentLifecycleChange>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                ChangeType = "Hire",
                EffectiveDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                ChangeType = "Promotion",
                EffectiveDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            },
        };

        _lifecycleRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(changes);

        var handler = new GetStaffMemberHistoryQueryHandler(
            _staffRepository,
            _lifecycleRepository,
            _idEncryption,
            _ids,
            _l,
            _currentUser
        );

        var query = new GetStaffMemberHistoryQuery("enc-staff-id");

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Count.Should().Be(2);
        result.Value[0].ChangeType.Should().Be("Hire");
        result.Value[1].ChangeType.Should().Be("Promotion");
    }
}
