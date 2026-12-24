using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Recruitment;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Hrms.Infrastructure.Providers;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.Recruitment;

public sealed class RecruitmentTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICandidateRepository _candidateRepo = Substitute.For<ICandidateRepository>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepo =
        Substitute.For<IEmploymentLifecycleChangeRepository>();
    private readonly IJobDefinitionRepository _jobDefRepo =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepo = Substitute.For<IJobGradeRepository>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _departmentReader = Substitute.For<IDepartmentReader>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public RecruitmentTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.Username.Returns("hr.admin");
        _currentUser.HasPermission("branches.scope-override").Returns(true);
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
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);

        _candidateRepo
            .GetNextCandidateCodeAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns("CND-000001");
        _staffRepo
            .GetNextEmployeeCodeAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000042");
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<ConvertCandidateToEmployeeResponse>>>
                >(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task<Result<ConvertCandidateToEmployeeResponse>>>>(
                    0
                )(ci.ArgAt<CancellationToken>(1))
            );
    }

    private IStaffMemberCreationService CreateStaffCreationService() =>
        new StaffMemberCreationService(
            _staffRepo,
            _enc,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            _featureChecker,
            _lifecycleRepo
        );

    // ── Create / Branch & Department Validation ─────────────────────────────

    [Fact]
    public async Task CreateCandidate_ShouldGenerateCode_LogActivity_AndReturnEncryptedId()
    {
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, _tenantId, "Main Campus", "MC", true));
        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    _tenantId,
                    "Coaching",
                    branchId,
                    true,
                    "COACH",
                    "Coaching",
                    "التدريب"
                )
            );

        Candidate? savedCandidate = null;
        CandidateActivity? savedActivity = null;
        await _candidateRepo.AddAsync(
            Arg.Do<Candidate>(c => savedCandidate = c),
            Arg.Any<CancellationToken>()
        );
        await _candidateRepo.AddActivityAsync(
            Arg.Do<CandidateActivity>(a => savedActivity = a),
            Arg.Any<CancellationToken>()
        );

        var handler = new CreateCandidateCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateCandidateCommand(
                FullName: "Tariq Mansour",
                Email: "tariq@example.com",
                Phone: "+201001234567",
                AppliedJobTitle: "Academy Coach",
                IntendedBranchId: branchId.ToString(),
                IntendedDepartmentId: deptId.ToString(),
                Source: "LinkedIn"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        savedCandidate.Should().NotBeNull();
        savedCandidate!.CandidateCode.Should().Be("CND-000001");
        savedCandidate.Status.Should().Be(CandidateStatus.New);
        savedActivity.Should().NotBeNull();
        savedActivity!.ActivityType.Should().Be("Created");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCandidate_ShouldFail_WhenDepartmentProvidedWithoutBranch()
    {
        var deptId = Guid.NewGuid();
        var handler = new CreateCandidateCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateCandidateCommand(
                FullName: "Tariq Mansour",
                IntendedDepartmentId: deptId.ToString()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _candidateRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<Candidate>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCandidate_ShouldFail_WhenDepartmentBelongsToDifferentBranch()
    {
        var branchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, _tenantId, "Branch A", "BA", true));
        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(new DepartmentSummary(deptId, _tenantId, "Dept X", otherBranchId, true));

        var handler = new CreateCandidateCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateCandidateCommand(
                FullName: "Tariq Mansour",
                IntendedBranchId: branchId.ToString(),
                IntendedDepartmentId: deptId.ToString()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    // ── Query Enrichment (Bilingual Department + Branch + JobGrade) ─────────

    [Fact]
    public async Task GetCandidates_ShouldResolveBranch_BilingualDepartment_AndConvertedCode()
    {
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var gradeId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000010",
            FullName = "Nadia Adel",
            IntendedBranchId = branchId,
            IntendedDepartmentId = deptId,
            JobGradeId = gradeId,
            ConvertedStaffMemberId = staffId,
            Status = CandidateStatus.Accepted,
        };

        _candidateRepo
            .GetPagedAsync(1, 20, null, null, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns(([candidate], 1));
        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, _tenantId, "Zayed Campus", "ZC", true));
        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    _tenantId,
                    "Performance",
                    branchId,
                    true,
                    "PERF",
                    "Performance",
                    "الأداء الرياضي"
                )
            );
        _jobGradeRepo
            .GetByIdAsync(gradeId, Arg.Any<CancellationToken>())
            .Returns(
                new JobGrade
                {
                    Id = gradeId,
                    TenantId = _tenantId,
                    Code = "G4",
                    Label = "Senior",
                }
            );
        _staffRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new StaffMember
                {
                    Id = staffId,
                    TenantId = _tenantId,
                    EmployeeCode = "EMP-000099",
                },
            ]);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetCandidatesQueryHandler(
            _candidateRepo,
            _enc,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _staffRepo,
            currentUser: _currentUser,
            scopeResolver: scopeResolver
        );

        var result = await handler.Handle(new GetCandidatesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(1);
        var row = result.Value.Items[0];
        row.IntendedBranchName.Should().Be("Zayed Campus");
        row.IntendedDepartmentNameEn.Should().Be("Performance");
        row.IntendedDepartmentNameAr.Should().Be("الأداء الرياضي");
        row.JobGradeLabel.Should().Be("Senior");
        row.ConvertedEmployeeCode.Should().Be("EMP-000099");
    }

    // ── Lifecycle State Transitions & Delete/Update Guards ──────────────────

    [Theory]
    [InlineData(CandidateStatus.New, CandidateStatus.Accepted)]
    [InlineData(CandidateStatus.Accepted, CandidateStatus.Screening)]
    [InlineData(CandidateStatus.Rejected, CandidateStatus.Accepted)]
    [InlineData(CandidateStatus.New, CandidateStatus.New)]
    public async Task ChangeStatus_ShouldRejectInvalidTransitions(
        CandidateStatus from,
        CandidateStatus to
    )
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = from,
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var handler = new ChangeCandidateStatusCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new ChangeCandidateStatusCommand(candidate.Id.ToString(), to),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidStatusTransition");
    }

    [Fact]
    public async Task ChangeStatus_ShouldAllowValidFinalDecision_AndLogFinalDecisionActivity()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.Interviewed,
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo
            .GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns(candidate);

        CandidateActivity? logged = null;
        await _candidateRepo.AddActivityAsync(
            Arg.Do<CandidateActivity>(a => logged = a),
            Arg.Any<CancellationToken>()
        );

        var handler = new ChangeCandidateStatusCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new ChangeCandidateStatusCommand(
                candidate.Id.ToString(),
                CandidateStatus.Accepted,
                "Strong technical & coaching skills"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        candidate.Status.Should().Be(CandidateStatus.Accepted);
        candidate.DecisionReason.Should().Be("Strong technical & coaching skills");
        logged.Should().NotBeNull();
        logged!.ActivityType.Should().Be("FinalDecision");
    }

    [Fact]
    public async Task DeleteCandidate_ShouldReturnConflict_WhenAlreadyConverted()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.Accepted,
            ConvertedStaffMemberId = Guid.NewGuid(),
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var handler = new DeleteCandidateCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
        var result = await handler.Handle(
            new DeleteCandidateCommand(candidate.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _candidateRepo.DidNotReceive().Delete(Arg.Any<Candidate>());
    }

    // ── Interview Scheduling, Rescheduling, Cancellation & Evaluation ───────

    [Fact]
    public async Task ScheduleInterview_ShouldAutoIncrementRound_AndAdvanceNewToInterviewScheduled()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.New,
        };
        var interviewerId = Guid.NewGuid();

        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo
            .GetInterviewsByCandidateIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns([
                new CandidateInterview
                {
                    Id = Guid.NewGuid(),
                    RoundNumber = 1,
                    Status = InterviewStatus.Completed,
                },
            ]);
        _staffRepo
            .GetByIdAsync(interviewerId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffMember
                {
                    Id = interviewerId,
                    TenantId = _tenantId,
                    FullName = "Coach Tarek",
                }
            );

        CandidateInterview? added = null;
        await _candidateRepo.AddInterviewAsync(
            Arg.Do<CandidateInterview>(i => added = i),
            Arg.Any<CancellationToken>()
        );

        var handler = new ScheduleCandidateInterviewCommandHandler(
            _candidateRepo,
            _staffRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var start = DateTime.UtcNow.AddDays(2);
        var end = start.AddHours(1);
        var result = await handler.Handle(
            new ScheduleCandidateInterviewCommand(
                candidate.Id.ToString(),
                InterviewType.Technical,
                start,
                end,
                InterviewerStaffMemberId: interviewerId.ToString(),
                LocationOrLink: "Pitch 1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.RoundNumber.Should().Be(2);
        added.InterviewerName.Should().Be("Coach Tarek");
        candidate.Status.Should().Be(CandidateStatus.InterviewScheduled);
    }

    [Fact]
    public async Task RescheduleAndCancelInterview_ShouldPreserveHistory_AndRejectCompleted()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.InterviewScheduled,
        };
        var origStart = DateTime.UtcNow.AddDays(1);
        var interview = new CandidateInterview
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidate.Id,
            RoundNumber = 1,
            Status = InterviewStatus.Scheduled,
            ScheduledStartUtc = origStart,
            ScheduledEndUtc = origStart.AddHours(1),
        };

        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo
            .GetInterviewByIdAsync(interview.Id, Arg.Any<CancellationToken>())
            .Returns(interview);

        var rescheduleHandler = new RescheduleCandidateInterviewCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
        var newStart = origStart.AddDays(1);
        var resReschedule = await rescheduleHandler.Handle(
            new RescheduleCandidateInterviewCommand(
                candidate.Id.ToString(),
                interview.Id.ToString(),
                newStart,
                newStart.AddHours(1)
            ),
            CancellationToken.None
        );

        resReschedule.IsSuccess.Should().BeTrue();
        interview.Status.Should().Be(InterviewStatus.Rescheduled);
        interview.RescheduledFromUtc.Should().Be(origStart);

        var cancelHandler = new CancelCandidateInterviewCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
        var resCancel = await cancelHandler.Handle(
            new CancelCandidateInterviewCommand(
                candidate.Id.ToString(),
                interview.Id.ToString(),
                "Interviewer unavailable"
            ),
            CancellationToken.None
        );

        resCancel.IsSuccess.Should().BeTrue();
        interview.Status.Should().Be(InterviewStatus.Cancelled);
        interview.CancellationReason.Should().Be("Interviewer unavailable");
        interview.IsDeleted.Should().BeFalse();

        // Rescheduling a cancelled interview must be rejected
        var resAfterCancel = await rescheduleHandler.Handle(
            new RescheduleCandidateInterviewCommand(
                candidate.Id.ToString(),
                interview.Id.ToString(),
                newStart.AddDays(1),
                newStart.AddDays(1).AddHours(1)
            ),
            CancellationToken.None
        );
        resAfterCancel.IsSuccess.Should().BeFalse();
        resAfterCancel.Error.Code.Should().Be("InvalidInterviewStatus");
    }

    [Fact]
    public async Task EvaluateInterview_ShouldAdvanceToInterviewed_OnlyWhenNoOpenRoundsRemain()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.InterviewScheduled,
        };
        var interview1 = new CandidateInterview
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidate.Id,
            RoundNumber = 1,
            Status = InterviewStatus.Scheduled,
        };
        var interview2 = new CandidateInterview
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidate.Id,
            RoundNumber = 2,
            Status = InterviewStatus.Scheduled,
        };

        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo
            .GetInterviewByIdAsync(interview1.Id, Arg.Any<CancellationToken>())
            .Returns(interview1);
        _candidateRepo
            .GetInterviewByIdAsync(interview2.Id, Arg.Any<CancellationToken>())
            .Returns(interview2);
        _candidateRepo
            .GetInterviewsByCandidateIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns([interview1, interview2]);

        var evalHandler = new EvaluateCandidateInterviewCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        // Evaluate round 1 while round 2 is still Scheduled -> candidate remains InterviewScheduled
        var res1 = await evalHandler.Handle(
            new EvaluateCandidateInterviewCommand(
                candidate.Id.ToString(),
                interview1.Id.ToString(),
                88,
                InterviewRecommendation.Hire,
                "Solid"
            ),
            CancellationToken.None
        );

        res1.IsSuccess.Should().BeTrue();
        interview1.Status.Should().Be(InterviewStatus.Completed);
        candidate.Status.Should().Be(CandidateStatus.InterviewScheduled);

        // Evaluate round 2 -> no open rounds remain -> advances to Interviewed
        var res2 = await evalHandler.Handle(
            new EvaluateCandidateInterviewCommand(
                candidate.Id.ToString(),
                interview2.Id.ToString(),
                94,
                InterviewRecommendation.StrongHire,
                "Top candidate"
            ),
            CancellationToken.None
        );

        res2.IsSuccess.Should().BeTrue();
        interview2.Status.Should().Be(InterviewStatus.Completed);
        candidate.Status.Should().Be(CandidateStatus.Interviewed);
    }

    // ── Document Upload & Download Session ──────────────────────────────────

    [Fact]
    public async Task UploadDocument_ShouldRejectDisallowedExtension_AndSaveAndRegisterAllowedFile()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.Screening,
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var fileService = Substitute.For<IFileService>();
        var registrar = Substitute.For<IMediaFileRegistrar>();
        fileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                "resume.pdf",
                "hrms-candidate-doc",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns("/api/files/hrms-candidate-docs/abc123.pdf");
        fileService.GetContentType(".pdf").Returns("application/pdf");

        var handler = new UploadCandidateDocumentCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            fileService,
            registrar,
            _scopeResolver
        );

        await using var badStream = new MemoryStream([1, 2, 3]);
        var badResult = await handler.Handle(
            new UploadCandidateDocumentCommand(
                candidate.Id.ToString(),
                badStream,
                "malware.exe",
                3
            ),
            CancellationToken.None
        );
        badResult.IsSuccess.Should().BeFalse();
        badResult.Error.Type.Should().Be(ErrorType.Validation);

        await using var goodStream = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
        var goodResult = await handler.Handle(
            new UploadCandidateDocumentCommand(
                candidate.Id.ToString(),
                goodStream,
                "resume.pdf",
                4,
                "application/pdf",
                CandidateDocumentType.CV,
                "Candidate CV"
            ),
            CancellationToken.None
        );

        goodResult.IsSuccess.Should().BeTrue();
        goodResult.Value.DocumentMediaId.Should().Be("/api/files/hrms-candidate-docs/abc123.pdf");
        await registrar
            .Received(1)
            .RegisterAsync(
                Arg.Is<MediaFileRegistration>(r =>
                    r.TenantId == _tenantId
                    && r.Owner != null
                    && r.Owner.EntityTypeKey == "hrms.candidate"
                    && r.Owner.EntityId == candidate.Id
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateDocumentDownloadSession_ShouldReturnSessionUrl()
    {
        var candidate = new Candidate { Id = Guid.NewGuid(), TenantId = _tenantId };
        var doc = new CandidateDocument
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidate.Id,
            DocumentMediaId = "/api/files/hrms-candidate-docs/abc123.pdf",
            FileName = "resume.pdf",
            Title = "CV",
        };

        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo.GetDocumentByIdAsync(doc.Id, Arg.Any<CancellationToken>()).Returns(doc);

        var downloadService = Substitute.For<IDownloadService>();
        downloadService
            .CreateDownloadSessionAsync(
                doc.DocumentMediaId,
                TimeSpan.FromMinutes(10),
                Arg.Any<CancellationToken>()
            )
            .Returns("sess-xyz");

        var handler = new CreateCandidateDocumentDownloadSessionCommandHandler(
            _candidateRepo,
            _enc,
            downloadService,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateCandidateDocumentDownloadSessionCommand(
                candidate.Id.ToString(),
                doc.Id.ToString()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SessionId.Should().Be("sess-xyz");
        result.Value.DownloadUrl.Should().Be("/api/v1/downloads/session/sess-xyz");
    }

    // ── Candidate-to-Employee Conversion ────────────────────────────────────

    [Fact]
    public async Task ConvertCandidate_ShouldCreateStaffWithNullIdentity_FutureHirePendingStart_AndNoAutoRoles()
    {
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var jobDefId = Guid.NewGuid();
        var futureHireDate = DateTime.UtcNow.Date.AddDays(14);

        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000005",
            FullName = "Kareem Nabil",
            Email = "kareem@example.com",
            Phone = "+201009998877",
            IntendedBranchId = branchId,
            IntendedDepartmentId = deptId,
            JobDefinitionId = jobDefId,
            AppliedJobTitle = "U15 Football Trainer",
            Status = CandidateStatus.Accepted,
        };

        _candidateRepo
            .GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns(candidate);
        _branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(branchId, _tenantId, "Main Campus", "MC", true));
        _departmentReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(
                new DepartmentSummary(
                    deptId,
                    _tenantId,
                    "Football",
                    branchId,
                    true,
                    "FB",
                    "Football",
                    "كرة القدم"
                )
            );
        _jobDefRepo
            .GetByIdAsync(jobDefId, Arg.Any<CancellationToken>())
            .Returns(
                new JobDefinition
                {
                    Id = jobDefId,
                    TenantId = _tenantId,
                    Code = "TRN",
                    Title = "Trainer",
                }
            );

        StaffMember? createdStaff = null;
        EmploymentLifecycleChange? createdHire = null;
        await _staffRepo.AddAsync(
            Arg.Do<StaffMember>(s => createdStaff = s),
            Arg.Any<CancellationToken>()
        );
        await _lifecycleRepo.AddAsync(
            Arg.Do<EmploymentLifecycleChange>(h => createdHire = h),
            Arg.Any<CancellationToken>()
        );

        _candidateRepo
            .TryMarkConvertedAsync(
                candidate.Id,
                _tenantId,
                Arg.Any<Guid>(),
                _userId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new ConvertCandidateToEmployeeCommandHandler(
            _candidateRepo,
            CreateStaffCreationService(),
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new ConvertCandidateToEmployeeCommand(
                CandidateId: candidate.Id.ToString(),
                HireDate: futureHireDate
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.EmployeeCode.Should().Be("EMP-000042");
        result.Value.HireDate.Should().Be(futureHireDate);
        result.Value.LifecycleStatus.Should().Be("PendingStart");

        createdStaff.Should().NotBeNull();
        createdStaff!.IdentityUserId.Should().BeNull();
        createdStaff.JobTitle.Should().Be("U15 Football Trainer");
        createdStaff.HomeBranchId.Should().Be(branchId);
        createdStaff.PrimaryDepartmentId.Should().Be(deptId);

        createdHire.Should().NotBeNull();
        createdHire!.ChangeType.Should().Be("Hire");
        createdHire.EffectiveDate.Should().Be(futureHireDate);

        // Must never query or provision Identity users/roles during conversion
        await _adminReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _customerAccountReader
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default, default);
        await _unitOfWork
            .Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<ConvertCandidateToEmployeeResponse>>>
                >(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConvertCandidate_ShouldRollbackAndReturnConflict_WhenConcurrentConversionWinsAtomicGuard()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000006",
            FullName = "Mona Samir",
            Status = CandidateStatus.Accepted,
        };

        _candidateRepo
            .GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns(candidate);
        _candidateRepo
            .TryMarkConvertedAsync(
                candidate.Id,
                _tenantId,
                Arg.Any<Guid>(),
                _userId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new ConvertCandidateToEmployeeCommandHandler(
            _candidateRepo,
            CreateStaffCreationService(),
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new ConvertCandidateToEmployeeCommand(candidate.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("CandidateAlreadyConverted");

        await _unitOfWork
            .Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<ConvertCandidateToEmployeeResponse>>>
                >(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConvertCandidate_ShouldReturnConflict_WhenUniqueEmployeeCodeRaceOccursDuringConcurrentConversion()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000007",
            FullName = "Tarek Adel",
            Status = CandidateStatus.Accepted,
        };

        var convertedCandidate = new Candidate
        {
            Id = candidate.Id,
            TenantId = _tenantId,
            CandidateCode = candidate.CandidateCode,
            FullName = candidate.FullName,
            Status = CandidateStatus.Accepted,
            ConvertedStaffMemberId = Guid.NewGuid(),
        };

        _candidateRepo
            .GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>())
            .Returns(candidate, convertedCandidate);

        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<ConvertCandidateToEmployeeResponse>>>
                >(),
                Arg.Any<CancellationToken>()
            )
            .Returns<Task<Result<ConvertCandidateToEmployeeResponse>>>(_ =>
                throw new InvalidOperationException(
                    "23505: duplicate key value violates unique constraint \"IX_staff_members_tenant_id_employee_code\""
                )
            );

        var handler = new ConvertCandidateToEmployeeCommandHandler(
            _candidateRepo,
            CreateStaffCreationService(),
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new ConvertCandidateToEmployeeCommand(candidate.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("CandidateAlreadyConverted");
    }

    [Fact]
    public async Task UpdateCandidate_ShouldRejectConcurrencyMismatch_AndBlockAfterConversion()
    {
        var rowVer1 = Guid.NewGuid().ToByteArray();
        var rowVer2 = Guid.NewGuid().ToByteArray();
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = "CND-000011",
            FullName = "Original Name",
            RowVersion = rowVer1,
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);

        var handler = new UpdateCandidateCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _branchReader,
            _departmentReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            _currentUser,
            _scopeResolver
        );

        var mismatch = await handler.Handle(
            new UpdateCandidateCommand(candidate.Id.ToString(), "New Name", RowVersion: rowVer2),
            CancellationToken.None
        );
        mismatch.IsSuccess.Should().BeFalse();
        mismatch.Error.Type.Should().Be(ErrorType.Conflict);
        mismatch.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);

        candidate.ConvertedStaffMemberId = Guid.NewGuid();
        var afterConvert = await handler.Handle(
            new UpdateCandidateCommand(candidate.Id.ToString(), "New Name", RowVersion: rowVer1),
            CancellationToken.None
        );
        afterConvert.IsSuccess.Should().BeFalse();
        afterConvert.Error.Type.Should().Be(ErrorType.Conflict);
        afterConvert.Error.Code.Should().Be("CandidateAlreadyConverted");
    }

    [Fact]
    public async Task DeleteCandidateDocument_ShouldSoftDeleteDocument_AndLogActivity()
    {
        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = CandidateStatus.Screening,
        };
        var doc = new CandidateDocument
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateId = candidate.Id,
            Title = "Portfolio",
            FileName = "portfolio.pdf",
            DocumentMediaId = "/api/files/hrms-candidate-docs/p.pdf",
        };
        _candidateRepo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        _candidateRepo.GetDocumentByIdAsync(doc.Id, Arg.Any<CancellationToken>()).Returns(doc);

        var handler = new DeleteCandidateDocumentCommandHandler(
            _candidateRepo,
            _enc,
            _unitOfWork,
            _l,
            _currentUser,
            _scopeResolver
        );
        var result = await handler.Handle(
            new DeleteCandidateDocumentCommand(candidate.Id.ToString(), doc.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _candidateRepo.Received(1).DeleteDocument(doc);
        await _candidateRepo
            .Received(1)
            .AddActivityAsync(
                Arg.Is<CandidateActivity>(a => a.ActivityType == "DocumentDeleted"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void MenuAndPermissionProviders_ShouldExposeRecruitmentInExactOrderAndPermissions()
    {
        var menuProvider = new HrmsMenuProvider();
        var group = menuProvider.GetMenuItems().Single(m => m.Slug == "hrms-group");
        var slugs = group
            .Children!.OrderBy(c => c.SortOrder)
            .Select(c => (c.Slug, c.SortOrder))
            .ToList();

        slugs
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    ("hrms-overview", 1),
                    ("hrms-recruitment", 2),
                    ("staff-members", 3),
                    ("employment-records", 4),
                    ("staff-assignments", 5),
                    ("staff-competencies", 6),
                    ("qualifications", 7),
                    ("certifications", 8),
                    ("staff-availabilities", 9),
                    ("job-positions", 10),
                    ("job-grades", 11),
                    ("payroll", 12),
                    ("work-schedules", 13),
                    ("shift-templates", 14),
                    ("attendance", 15),
                    ("leaves", 16),
                    ("hrms-projects", 17),
                    ("hrms-daily-wages", 18),
                    ("hrms-project-costs", 19),
                    ("hrms-employee-operations", 20),
                    ("hrms-statutory-compliance", 21),
                },
                opts => opts.WithStrictOrdering()
            );

        var recruitmentItem = group.Children!.Single(c => c.Slug == "hrms-recruitment");
        recruitmentItem.Route.Should().Be("/hrms/recruitment");
        recruitmentItem.Icon.Should().Be("UserPlus");
        recruitmentItem.Resource.Should().Be("candidates");

        var permProvider = new HrmsPermissionProvider();
        var codes = permProvider
            .GetPermissions()
            .Select(p => $"{p.Resource}.{p.Action}")
            .ToHashSet();
        codes
            .Should()
            .Contain(
                new[]
                {
                    "candidates.view",
                    "candidates.create",
                    "candidates.update",
                    "candidates.delete",
                    "candidates.convert",
                    "interviews.view",
                    "interviews.manage",
                }
            );
    }

    [Fact]
    public async Task CandidateRepository_ShouldGenerateSequentialCode_FilterPaged_AndLoadDetails()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase($"hrms-recruitment-{Guid.NewGuid():N}")
            .Options;

        await using var ctx = new PostgreSqlHrmsDbContext(
            options,
            new Core.Infrastructure.Database.DatabaseOptions(),
            _currentUser
        );

        var repo = new CandidateRepository(ctx);

        var code1 = await repo.GetNextCandidateCodeAsync(_tenantId);
        code1.Should().Be("CND-000001");

        var c1 = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            CandidateCode = code1,
            FullName = "Amira Fathy",
            Email = "amira@club.eg",
            Status = CandidateStatus.InterviewScheduled,
            Source = "Referral",
            ApplicationDate = DateTime.UtcNow.Date,
        };
        await repo.AddAsync(c1);
        await repo.AddInterviewAsync(
            new CandidateInterview
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                CandidateId = c1.Id,
                RoundNumber = 1,
                InterviewType = InterviewType.Technical,
                ScheduledStartUtc = DateTime.UtcNow.AddDays(1),
                ScheduledEndUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
                InterviewerName = "Coach",
            }
        );
        await repo.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                CandidateId = c1.Id,
                ActivityType = "Created",
                Summary = "Created",
                OccurredAtUtc = DateTime.UtcNow,
            }
        );
        await ctx.SaveChangesAsync();

        var code2 = await repo.GetNextCandidateCodeAsync(_tenantId);
        code2.Should().Be("CND-000002");

        var (paged, total) = await repo.GetPagedAsync(
            1,
            20,
            search: "amira",
            status: CandidateStatus.InterviewScheduled
        );
        total.Should().Be(1);
        paged.Should().ContainSingle(c => c.Id == c1.Id);

        var detailed = await repo.GetDetailedByIdAsync(c1.Id);
        detailed.Should().NotBeNull();
        detailed!.Interviews.Should().HaveCount(1);
        detailed.Activities.Should().HaveCount(1);
    }
}
