using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Application.Queries.Recruitment;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class UatRemediationTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public UatRemediationTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.Username.Returns("ahlyadmin");
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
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
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
    }

    [Fact]
    public async Task UAT002_CandidateNotes_ShouldBePreservedInListAndUpdate()
    {
        var repo = Substitute.For<ICandidateRepository>();
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();
        var jobDefRepo = Substitute.For<IJobDefinitionRepository>();
        var jobGradeRepo = Substitute.For<IJobGradeRepository>();

        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000010",
            FullName = "Nour El-Din",
            Notes = "Strong bilingual recruiter background.",
            Status = CandidateStatus.New,
            ApplicationDate = new DateTime(2026, 11, 29),
        };

        repo.GetPagedAsync(1, 20, null, null, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((new List<Candidate> { candidate }, 1));

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var listHandler = new GetCandidatesQueryHandler(
            repo,
            _enc,
            branchReader,
            deptReader,
            jobDefRepo,
            jobGradeRepo,
            null,
            currentUser: _currentUser,
            scopeResolver: scopeResolver
        );

        var listResult = await listHandler.Handle(new GetCandidatesQuery(), CancellationToken.None);
        listResult.IsSuccess.Should().BeTrue();
        listResult.Value.Items.Should().HaveCount(1);
        listResult.Value.Items[0].Notes.Should().Be("Strong bilingual recruiter background.");

        repo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        var updateHandler = new UpdateCandidateCommandHandler(
            repo,
            _enc,
            _unitOfWork,
            branchReader,
            deptReader,
            jobDefRepo,
            jobGradeRepo,
            _l,
            _currentUser,
            _scopeResolver
        );

        var updateResult = await updateHandler.Handle(
            new UpdateCandidateCommand(
                Id: candidate.Id.ToString(),
                FullName: "Nour El-Din Updated",
                Notes: "Updated recruiter notes"
            ),
            CancellationToken.None
        );

        updateResult.IsSuccess.Should().BeTrue();
        candidate.Notes.Should().Be("Updated recruiter notes");
    }

    [Fact]
    public async Task UAT003_CandidateWithUnassignedPositionAndAppliedTitle_ShouldPreserveDistinction()
    {
        var repo = Substitute.For<ICandidateRepository>();
        var jobDefRepo = Substitute.For<IJobDefinitionRepository>();
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000011",
            FullName = "Youssef Ahmed",
            JobDefinitionId = null,
            AppliedJobTitle = "Recruitment Specialist",
            Status = CandidateStatus.Accepted,
            ApplicationDate = new DateTime(2026, 11, 29),
        };

        repo.GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var detailHandler = new GetCandidateByIdQueryHandler(
            repo,
            _enc,
            _l,
            _currentUser,
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            jobDefRepo,
            Substitute.For<IJobGradeRepository>(),
            null
        );

        var detail = await detailHandler.Handle(
            new GetCandidateByIdQuery(candidate.Id.ToString()),
            CancellationToken.None
        );
        detail.IsSuccess.Should().BeTrue();
        detail.Value.JobDefinitionId.Should().BeNull();
        detail.Value.JobDefinitionTitle.Should().BeNull();
        detail.Value.AppliedJobTitle.Should().Be("Recruitment Specialist");

        // Also when Official Job Definition IS assigned without AppliedJobTitle, they stay distinct
        var jobDefId = Guid.NewGuid();
        jobDefRepo
            .GetByIdAsync(jobDefId, Arg.Any<CancellationToken>())
            .Returns(
                new JobDefinition
                {
                    Id = jobDefId,
                    TenantId = _tenantId,
                    Title = "HR Specialist",
                }
            );
        candidate.JobDefinitionId = jobDefId;
        candidate.AppliedJobTitle = null;

        var detailWithDef = await detailHandler.Handle(
            new GetCandidateByIdQuery(candidate.Id.ToString()),
            CancellationToken.None
        );
        detailWithDef.IsSuccess.Should().BeTrue();
        detailWithDef.Value.JobDefinitionTitle.Should().Be("HR Specialist");
        detailWithDef.Value.AppliedJobTitle.Should().BeNull();
    }

    [Fact]
    public async Task UAT007_RescheduleInterview_ShouldStoreReasonSeparatelyAndResolveLegacyReasonFromActivity()
    {
        var repo = Substitute.For<ICandidateRepository>();
        var candidateId = Guid.NewGuid();
        var interviewId = Guid.NewGuid();

        var candidate = new Candidate
        {
            Id = candidateId,
            TenantId = _tenantId,
            CandidateCode = "CND-000001",
            FullName = "Youssef",
            Status = CandidateStatus.InterviewScheduled,
        };

        var interview = new CandidateInterview
        {
            Id = interviewId,
            TenantId = _tenantId,
            CandidateId = candidateId,
            RoundNumber = 1,
            InterviewType = InterviewType.PhoneScreen,
            ScheduledStartUtc = new DateTime(2026, 11, 30, 9, 59, 0, DateTimeKind.Utc),
            ScheduledEndUtc = new DateTime(2026, 11, 30, 10, 44, 0, DateTimeKind.Utc),
            InterviewerName = "Mahmoud",
            Status = InterviewStatus.Scheduled,
            Notes = "Initial scheduling note",
        };

        repo.GetByIdAsync(candidateId, Arg.Any<CancellationToken>()).Returns(candidate);
        repo.GetInterviewByIdAsync(interviewId, Arg.Any<CancellationToken>()).Returns(interview);

        var handler = new RescheduleCandidateInterviewCommandHandler(
            repo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
        var res = await handler.Handle(
            new RescheduleCandidateInterviewCommand(
                CandidateId: candidateId.ToString(),
                InterviewId: interviewId.ToString(),
                ScheduledStartUtc: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc),
                ScheduledEndUtc: new DateTime(2026, 12, 1, 13, 0, 0, DateTimeKind.Utc),
                Reason: "ضغط عمل"
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        interview.RescheduleReason.Should().Be("ضغط عمل");
        interview.Notes.Should().Be("Initial scheduling note");
        res.Value.RescheduleReason.Should().Be("ضغط عمل");

        // Legacy interview fallback check: entity has null RescheduleReason, activity has Details = "ضغط عمل"
        var legacyInterview = new CandidateInterview
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidateId,
            RoundNumber = 1,
            InterviewType = InterviewType.PhoneScreen,
            ScheduledStartUtc = DateTime.UtcNow,
            ScheduledEndUtc = DateTime.UtcNow.AddHours(1),
            RescheduledFromUtc = DateTime.UtcNow.AddDays(-1),
            RescheduleReason = null,
            Notes = "Post-evaluation note",
        };
        candidate.Interviews.Add(legacyInterview);
        candidate.Activities.Add(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                CandidateId = candidateId,
                ActivityType = "InterviewRescheduled",
                Summary =
                    "Round 1 (PhoneScreen) rescheduled from 2026-11-30 09:59:00Z to 2026-12-01 12:00:00Z.",
                Details = "ضغط عمل",
                OccurredAtUtc = DateTime.UtcNow,
            }
        );

        repo.GetDetailedByIdAsync(candidateId, Arg.Any<CancellationToken>()).Returns(candidate);
        var queryHandler = new GetCandidateByIdQueryHandler(repo, _enc, _l, _currentUser);
        var projectedRes = await queryHandler.Handle(
            new GetCandidateByIdQuery(candidateId.ToString()),
            CancellationToken.None
        );
        projectedRes.IsSuccess.Should().BeTrue();
        var projected = projectedRes.Value;

        projected.Interviews.Should().HaveCount(1);
        projected.Interviews[0].RescheduleReason.Should().Be("ضغط عمل");
        projected.History.Should().HaveCount(1);
        projected.History[0].Metadata.Should().NotBeNull();
        projected.History[0].Metadata!["round"].Should().Be("1");
    }

    [Fact]
    public async Task UAT004_GetStaffMemberHistory_ShouldIncludeLocalizedDepartmentAndOrgMetadata()
    {
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var lifecycleRepo = Substitute.For<IEmploymentLifecycleChangeRepository>();
        var ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();

        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-000004",
            FirstName = "Youssef",
            JobTitle = "Recruitment Specialist",
        };
        var change = new EmploymentLifecycleChange
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staffId,
            ChangeType = "Hire",
            EffectiveDate = new DateTime(2026, 11, 29),
            Reason = "Converted from recruitment candidate CND-000001",
            NewHomeBranchId = branchId,
            NewPrimaryDepartmentId = deptId,
            NewSummary =
                "Hired as Recruitment Specialist (EMP-000004) | Branch: Gezira Main Campus, Dept: Recruitment",
        };

        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        lifecycleRepo
            .GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(new List<EmploymentLifecycleChange> { change });
        branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, _tenantId, "Gezira Main Campus", "GMC", true));
        deptReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    _tenantId,
                    "Recruitment",
                    branchId,
                    true,
                    "DEPT-HR-REC",
                    "Recruitment",
                    "التوظيف والاستقطاب"
                )
            );

        var handler = new GetStaffMemberHistoryQueryHandler(
            staffRepo,
            lifecycleRepo,
            _enc,
            ids,
            _l,
            _currentUser,
            branchReader,
            deptReader
        );

        var result = await handler.Handle(
            new GetStaffMemberHistoryQuery(staffId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value[0].Metadata!["employeeCode"].Should().Be("EMP-000004");
        result.Value[0].Metadata!["newBranchName"].Should().Be("Gezira Main Campus");
        result.Value[0].Metadata!["newDepartmentNameEn"].Should().Be("Recruitment");
        result.Value[0].Metadata!["newDepartmentNameAr"].Should().Be("التوظيف والاستقطاب");
    }

    [Fact]
    public async Task UAT008_GetEmploymentRecords_ShouldEnrichStaffCodeAndName()
    {
        var recRepo = Substitute.For<IEmploymentRecordRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));

        var staffId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var rec = new EmploymentRecord
        {
            Id = recordId,
            TenantId = _tenantId,
            StaffMemberId = staffId.ToString(),
            EmploymentType = "FullTime",
            StartDate = new DateTime(2026, 11, 29),
        };

        recRepo
            .GetPagedAsync(1, 20, null, null, null, Arg.Any<CancellationToken>())
            .Returns((new List<EmploymentRecord> { rec }, 1));
        staffRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<StaffMember>
                {
                    new()
                    {
                        Id = staffId,
                        TenantId = _tenantId,
                        EmployeeCode = "EMP-000004",
                        FullName = "يوسف أحمد عبد الله",
                        FirstName = "يوسف",
                    },
                }
            );

        var handler = new GetEmploymentRecordsQueryHandler(recRepo, ids, staffRepo, _enc);
        var res = await handler.Handle(new GetEmploymentRecordsQuery(), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.Items.Should().HaveCount(1);
        res.Value.Items[0].StaffMemberCode.Should().Be("EMP-000004");
        res.Value.Items[0].StaffMemberName.Should().Be("يوسف أحمد عبد الله");
    }

    [Fact]
    public async Task UAT009_StaffMemberCreationWithoutProbationDates_ShouldLeaveProbationOutcomeNull()
    {
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(_tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        staffRepo
            .GetNextEmployeeCodeAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000099");

        var svc = new StaffMemberCreationService(
            staffRepo,
            _enc,
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            _l,
            featureChecker,
            null
        );

        var resWithoutDates = await svc.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: _tenantId,
                IdentityUserId: null,
                FirstName: null,
                LastName: null,
                Email: null,
                Phone: null,
                JobTitle: "Recruiter",
                EmployeeCode: null,
                HireDate: new DateTime(2026, 11, 29),
                FullName: "Test Employee"
            ),
            CancellationToken.None
        );

        resWithoutDates.IsSuccess.Should().BeTrue();
        resWithoutDates.Value.StaffMember.ProbationOutcome.Should().BeNull();
        resWithoutDates.Value.StaffMember.ProbationStartDate.Should().BeNull();
        resWithoutDates.Value.StaffMember.ProbationEndDate.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(12.345)]
    public void UAT011_MonetaryValidators_ShouldRejectZeroNegativeAndInvalidScale(
        decimal invalidAmount
    )
    {
        var compValidator = new CreateCompensationComponentCommandValidator();
        var compRes = compValidator.Validate(
            new CreateCompensationComponentCommand(
                new CreateCompensationComponentRequest(
                    "staff-1",
                    CompensationComponentCategory.Allowance,
                    CompensationComponentFrequency.MonthlyRecurring,
                    "Transport",
                    null,
                    invalidAmount,
                    "EGP",
                    new DateOnly(2026, 11, 29)
                )
            )
        );
        compRes.IsValid.Should().BeFalse();

        var rateValidator = new RegisterCompensationRateCommandValidator();
        var rateRes = rateValidator.Validate(
            new RegisterCompensationRateCommand(
                new RegisterCompensationRequest(
                    "staff-1",
                    WageBasis.Monthly,
                    invalidAmount,
                    "EGP",
                    new DateOnly(2026, 11, 29)
                )
            )
        );
        rateRes.IsValid.Should().BeFalse();

        var contractValidator = new CreateEmploymentContractCommandValidator();
        var contractRes = contractValidator.Validate(
            new CreateEmploymentContractCommand(
                new CreateEmploymentContractRequest(
                    "staff-1",
                    null,
                    "Permanent",
                    new DateTime(2026, 11, 29),
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    invalidAmount,
                    "EGP",
                    null,
                    null,
                    null
                )
            )
        );
        contractRes.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task UAT012_UpdateBlockedWhenFinalizedPayrollOverlaps_AndReviseClosesPriorSafely()
    {
        var compId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var existing = new CompensationComponent
        {
            Id = compId,
            TenantId = _tenantId,
            StaffMemberId = staffId,
            Category = CompensationComponentCategory.Allowance,
            Frequency = CompensationComponentFrequency.MonthlyRecurring,
            Title = "Transportation Allowance",
            Amount = 1000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 11, 1),
            EffectiveTo = null,
            Status = CompensationComponentStatus.Active,
        };

        var compRepo = Substitute.For<ICompensationComponentRepository>();
        var payrollRepo = Substitute.For<IPayrollRunRepository>();
        var ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));

        compRepo.GetByIdAsync(compId, Arg.Any<CancellationToken>()).Returns(existing);

        var novPeriod = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Year = 2026,
            Month = 11,
            StartDate = new DateOnly(2026, 11, 1),
            EndDate = new DateOnly(2026, 11, 30),
        };
        payrollRepo
            .ListRunsAsync(null, Arg.Any<CancellationToken>())
            .Returns(
                new List<PayrollRun>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = _tenantId,
                        Status = PayrollRunStatus.Finalized,
                        PayrollPeriod = novPeriod,
                    },
                }
            );

        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo
            .GetByIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffId, TenantId = _tenantId });

        var updateHandler = new UpdateCompensationComponentCommandHandler(
            compRepo,
            _enc,
            _unitOfWork,
            ids,
            _currentUser,
            payrollRepo,
            staffRepo,
            _scopeResolver
        );

        var blockedUpdate = await updateHandler.Handle(
            new UpdateCompensationComponentCommand(
                compId.ToString(),
                new UpdateCompensationComponentRequest(
                    "Transportation Allowance",
                    null,
                    1500m,
                    "EGP",
                    new DateOnly(2026, 11, 1),
                    null,
                    false,
                    false,
                    CompensationComponentStatus.Active
                )
            ),
            CancellationToken.None
        );

        blockedUpdate.IsSuccess.Should().BeFalse();
        blockedUpdate.Error.Code.Should().Be("FinalizedPayrollSnapshotLocked");

        // Now test effective-dated revision starting December 1 (strictly after finalized November run)
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<CompensationComponent>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task<CompensationComponent>>>(0)(
                    ci.ArgAt<CancellationToken>(1)
                )
            );

        var reviseHandler = new ReviseCompensationComponentCommandHandler(
            compRepo,
            _enc,
            _unitOfWork,
            ids,
            _currentUser,
            payrollRepo,
            staffRepo,
            _scopeResolver
        );

        var reviseRes = await reviseHandler.Handle(
            new ReviseCompensationComponentCommand(
                compId.ToString(),
                new ReviseCompensationComponentRequest(
                    Amount: 1500m,
                    Currency: "EGP",
                    EffectiveFrom: new DateOnly(2026, 12, 1)
                )
            ),
            CancellationToken.None
        );

        reviseRes.IsSuccess.Should().BeTrue();
        existing.EffectiveTo.Should().Be(new DateOnly(2026, 11, 30));
        existing.Status.Should().Be(CompensationComponentStatus.Active);
        reviseRes.Value.Amount.Should().Be(1500m);
        reviseRes.Value.EffectiveFrom.Should().Be(new DateOnly(2026, 12, 1));
    }
}
