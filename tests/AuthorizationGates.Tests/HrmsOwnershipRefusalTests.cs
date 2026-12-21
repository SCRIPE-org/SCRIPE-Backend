using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.Queries;
using Hrms.Application.Queries.Recruitment;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class HrmsOwnershipRefusalTests
{
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateStaffMemberCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a staff member unless they are a Super Admin"
    )]
    public async Task UpdateStaffMember_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateHandler(caller, entity)
            .Handle(
                new UpdateStaffMemberCommand(
                    staffId.ToString(),
                    null,
                    "Omar",
                    "Khaled",
                    "omar@test.local"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateStaffMember_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember
        {
            Id = staffId,
            TenantId = Guid.NewGuid(),
            HireDate = DateTime.UtcNow,
        };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateHandler(caller, entity)
            .Handle(
                new UpdateStaffMemberCommand(
                    staffId.ToString(),
                    null,
                    "Omar",
                    "Khaled",
                    "omar@test.local"
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteStaffMemberCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a staff member unless they are a Super Admin"
    )]
    public async Task DeleteStaffMember_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteHandler(caller, entity)
            .Handle(new DeleteStaffMemberCommand(staffId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteStaffMember_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteHandler(caller, entity)
            .Handle(new DeleteStaffMemberCommand(staffId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffMemberByIdQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading a staff member unless they are a Super Admin"
    )]
    public async Task GetStaffMemberById_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildGetByIdHandler(caller, entity)
            .Handle(new GetStaffMemberByIdQuery(staffId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task GetStaffMemberById_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var entity = new StaffMember
        {
            Id = staffId,
            TenantId = Guid.NewGuid(),
            HireDate = DateTime.UtcNow,
        };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildGetByIdHandler(caller, entity)
            .Handle(new GetStaffMemberByIdQuery(staffId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    private UpdateStaffMemberCommandHandler BuildUpdateHandler(
        ICurrentUser caller,
        StaffMember entity
    ) =>
        new(
            StaffRepoReturning(entity),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            _l,
            caller
        );

    private DeleteStaffMemberCommandHandler BuildDeleteHandler(
        ICurrentUser caller,
        StaffMember entity
    ) => new(StaffRepoReturning(entity), _enc, Substitute.For<IHrmsUnitOfWork>(), _l, caller);

    private GetStaffMemberByIdQueryHandler BuildGetByIdHandler(
        ICurrentUser caller,
        StaffMember entity
    ) =>
        new(
            StaffRepoReturning(entity),
            _enc,
            new SecureIdMapper(new Core.Application.Security.ScripeSecureIdCodec(_enc)),
            _l,
            currentUser: caller
        );

    private static IStaffMemberRepository StaffRepoReturning(StaffMember entity)
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  Recruitment & Interviews Ownership Refusal Gates
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCandidateByIdQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading a candidate unless they are a Super Admin"
    )]
    public async Task GetCandidateById_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildGetCandidateByIdHandler(caller, candidate)
            .Handle(new GetCandidateByIdQuery(candidate.Id.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task GetCandidateById_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildGetCandidateByIdHandler(caller, candidate)
            .Handle(new GetCandidateByIdQuery(candidate.Id.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateCandidateCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a candidate unless they are a Super Admin"
    )]
    public async Task UpdateCandidate_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateCandidateHandler(caller, candidate)
            .Handle(
                new UpdateCandidateCommand(candidate.Id.ToString(), "Omar Khaled"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateCandidate_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateCandidateHandler(caller, candidate)
            .Handle(
                new UpdateCandidateCommand(candidate.Id.ToString(), "Omar Khaled"),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteCandidateCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a candidate unless they are a Super Admin"
    )]
    public async Task DeleteCandidate_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteCandidateHandler(caller, candidate)
            .Handle(new DeleteCandidateCommand(candidate.Id.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteCandidate_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteCandidateHandler(caller, candidate)
            .Handle(new DeleteCandidateCommand(candidate.Id.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ChangeCandidateStatusCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller changing candidate status unless they are a Super Admin"
    )]
    public async Task ChangeCandidateStatus_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildChangeStatusHandler(caller, candidate)
            .Handle(
                new ChangeCandidateStatusCommand(
                    candidate.Id.ToString(),
                    CandidateStatus.Screening
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task ChangeCandidateStatus_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildChangeStatusHandler(caller, candidate)
            .Handle(
                new ChangeCandidateStatusCommand(
                    candidate.Id.ToString(),
                    CandidateStatus.Screening
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ScheduleCandidateInterviewCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller scheduling an interview unless they are a Super Admin"
    )]
    public async Task ScheduleCandidateInterview_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildScheduleInterviewHandler(caller, candidate)
            .Handle(
                new ScheduleCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    InterviewType.Technical,
                    DateTime.UtcNow.AddDays(1),
                    DateTime.UtcNow.AddDays(1).AddHours(1),
                    InterviewerName: "Coach Tarek"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task ScheduleCandidateInterview_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildScheduleInterviewHandler(caller, candidate)
            .Handle(
                new ScheduleCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    InterviewType.Technical,
                    DateTime.UtcNow.AddDays(1),
                    DateTime.UtcNow.AddDays(1).AddHours(1),
                    InterviewerName: "Coach Tarek"
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RescheduleCandidateInterviewCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller rescheduling an interview unless they are a Super Admin"
    )]
    public async Task RescheduleCandidateInterview_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildRescheduleInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new RescheduleCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    DateTime.UtcNow.AddDays(2),
                    DateTime.UtcNow.AddDays(2).AddHours(1)
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task RescheduleCandidateInterview_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildRescheduleInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new RescheduleCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    DateTime.UtcNow.AddDays(2),
                    DateTime.UtcNow.AddDays(2).AddHours(1)
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CancelCandidateInterviewCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller cancelling an interview unless they are a Super Admin"
    )]
    public async Task CancelCandidateInterview_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildCancelInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new CancelCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    "Conflict"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task CancelCandidateInterview_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildCancelInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new CancelCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    "Conflict"
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(EvaluateCandidateInterviewCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller evaluating an interview unless they are a Super Admin"
    )]
    public async Task EvaluateCandidateInterview_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildEvaluateInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new EvaluateCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    85,
                    InterviewRecommendation.Hire
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task EvaluateCandidateInterview_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var interviewId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildEvaluateInterviewHandler(caller, candidate, interviewId)
            .Handle(
                new EvaluateCandidateInterviewCommand(
                    candidate.Id.ToString(),
                    interviewId.ToString(),
                    85,
                    InterviewRecommendation.Hire
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UploadCandidateDocumentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller uploading a candidate document unless they are a Super Admin"
    )]
    public async Task UploadCandidateDocument_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.Authenticated();
        await using var stream = new MemoryStream([1, 2, 3]);

        var result = await BuildUploadDocumentHandler(caller, candidate)
            .Handle(
                new UploadCandidateDocumentCommand(candidate.Id.ToString(), stream, "cv.pdf", 3),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UploadCandidateDocument_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var caller = FakeCurrentUser.SuperAdmin();
        await using var stream = new MemoryStream([1, 2, 3]);

        var result = await BuildUploadDocumentHandler(caller, candidate)
            .Handle(
                new UploadCandidateDocumentCommand(candidate.Id.ToString(), stream, "cv.pdf", 3),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateCandidateDocumentDownloadSessionCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller creating a document download session unless they are a Super Admin"
    )]
    public async Task CreateCandidateDocumentDownloadSession_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDownloadSessionHandler(caller, candidate, docId)
            .Handle(
                new CreateCandidateDocumentDownloadSessionCommand(
                    candidate.Id.ToString(),
                    docId.ToString()
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task CreateCandidateDocumentDownloadSession_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDownloadSessionHandler(caller, candidate, docId)
            .Handle(
                new CreateCandidateDocumentDownloadSessionCommand(
                    candidate.Id.ToString(),
                    docId.ToString()
                ),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCandidateDocumentFileQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller downloading a candidate document unless they are a Super Admin"
    )]
    public async Task GetCandidateDocumentFile_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDownloadFileHandler(caller, candidate, docId)
            .Handle(
                new GetCandidateDocumentFileQuery(candidate.Id.ToString(), docId.ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task GetCandidateDocumentFile_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDownloadFileHandler(caller, candidate, docId)
            .Handle(
                new GetCandidateDocumentFileQuery(candidate.Id.ToString(), docId.ToString()),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteCandidateDocumentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a candidate document unless they are a Super Admin"
    )]
    public async Task DeleteCandidateDocument_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteDocumentHandler(caller, candidate, docId)
            .Handle(
                new DeleteCandidateDocumentCommand(candidate.Id.ToString(), docId.ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteCandidateDocument_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate();
        var docId = Guid.NewGuid();
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteDocumentHandler(caller, candidate, docId)
            .Handle(
                new DeleteCandidateDocumentCommand(candidate.Id.ToString(), docId.ToString()),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ConvertCandidateToEmployeeCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller converting a candidate to an employee unless they are a Super Admin"
    )]
    public async Task ConvertCandidateToEmployee_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var candidate = NewCandidate(CandidateStatus.Accepted);
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildConvertHandler(caller, candidate)
            .Handle(
                new ConvertCandidateToEmployeeCommand(candidate.Id.ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task ConvertCandidateToEmployee_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var candidate = NewCandidate(CandidateStatus.New);
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildConvertHandler(caller, candidate)
            .Handle(
                new ConvertCandidateToEmployeeCommand(candidate.Id.ToString()),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CalculateLeaveWorkingDaysQueryHandler),
        "TENANT_ACCESS_DENIED refuses a caller calculating working days for a foreign or null-tenant staff member unless Super Admin"
    )]
    public async Task CalculateLeaveWorkingDays_ShouldRefuse_WhenCallerIsForeignTenantOrNotSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var caller = FakeCurrentUser.Authenticated();

        var handler = new CalculateLeaveWorkingDaysQueryHandler(
            Substitute.For<IScheduleAwareLeaveCalculator>(),
            staffRepo,
            _enc,
            caller
        );

        var result = await handler.Handle(
            new CalculateLeaveWorkingDaysQuery(
                staffId.ToString(),
                new DateOnly(2027, 2, 7),
                new DateOnly(2027, 2, 9)
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task CalculateLeaveWorkingDays_ShouldNotRefuseTenant_WhenCallerIsSuperAdmin()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember { Id = staffId, TenantId = Guid.NewGuid() };
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var caller = FakeCurrentUser.SuperAdmin();

        var handler = new CalculateLeaveWorkingDaysQueryHandler(
            Substitute.For<IScheduleAwareLeaveCalculator>(),
            staffRepo,
            _enc,
            caller
        );

        var result = await handler.Handle(
            new CalculateLeaveWorkingDaysQuery(
                staffId.ToString(),
                new DateOnly(2027, 2, 7),
                new DateOnly(2027, 2, 9)
            ),
            CancellationToken.None
        );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    private static Candidate NewCandidate(CandidateStatus status = CandidateStatus.New) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            CandidateCode = "CND-000001",
            FullName = "Sara Ahmed",
            Status = status,
        };

    private static ICandidateRepository CandidateRepoReturning(
        Candidate candidate,
        CandidateInterview? interview = null,
        CandidateDocument? document = null
    )
    {
        var repo = Substitute.For<ICandidateRepository>();
        repo.GetByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        repo.GetDetailedByIdAsync(candidate.Id, Arg.Any<CancellationToken>()).Returns(candidate);
        if (interview != null)
        {
            repo.GetInterviewByIdAsync(interview.Id, Arg.Any<CancellationToken>())
                .Returns(interview);
            repo.GetInterviewsByCandidateIdAsync(candidate.Id, Arg.Any<CancellationToken>())
                .Returns([interview]);
        }
        else
        {
            repo.GetInterviewsByCandidateIdAsync(candidate.Id, Arg.Any<CancellationToken>())
                .Returns([]);
        }
        if (document != null)
        {
            repo.GetDocumentByIdAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        }
        return repo;
    }

    private GetCandidateByIdQueryHandler BuildGetCandidateByIdHandler(
        ICurrentUser caller,
        Candidate candidate
    ) => new(CandidateRepoReturning(candidate), _enc, _l, caller);

    private UpdateCandidateCommandHandler BuildUpdateCandidateHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(
            CandidateRepoReturning(candidate),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            _l,
            caller
        );

    private DeleteCandidateCommandHandler BuildDeleteCandidateHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(CandidateRepoReturning(candidate), _enc, Substitute.For<IHrmsUnitOfWork>(), _l, caller);

    private ChangeCandidateStatusCommandHandler BuildChangeStatusHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(CandidateRepoReturning(candidate), _enc, Substitute.For<IHrmsUnitOfWork>(), _l, caller);

    private ScheduleCandidateInterviewCommandHandler BuildScheduleInterviewHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(
            CandidateRepoReturning(candidate),
            Substitute.For<IStaffMemberRepository>(),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );

    private RescheduleCandidateInterviewCommandHandler BuildRescheduleInterviewHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid interviewId
    )
    {
        var interview = new CandidateInterview
        {
            Id = interviewId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            RoundNumber = 1,
            Status = InterviewStatus.Scheduled,
            ScheduledStartUtc = DateTime.UtcNow.AddDays(1),
            ScheduledEndUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
        };
        return new(
            CandidateRepoReturning(candidate, interview: interview),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );
    }

    private CancelCandidateInterviewCommandHandler BuildCancelInterviewHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid interviewId
    )
    {
        var interview = new CandidateInterview
        {
            Id = interviewId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            RoundNumber = 1,
            Status = InterviewStatus.Scheduled,
        };
        return new(
            CandidateRepoReturning(candidate, interview: interview),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );
    }

    private EvaluateCandidateInterviewCommandHandler BuildEvaluateInterviewHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid interviewId
    )
    {
        var interview = new CandidateInterview
        {
            Id = interviewId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            RoundNumber = 1,
            Status = InterviewStatus.Scheduled,
        };
        return new(
            CandidateRepoReturning(candidate, interview: interview),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );
    }

    private UploadCandidateDocumentCommandHandler BuildUploadDocumentHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(
            CandidateRepoReturning(candidate),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller,
            Substitute.For<IFileService>(),
            Substitute.For<IMediaFileRegistrar>()
        );

    private CreateCandidateDocumentDownloadSessionCommandHandler BuildDownloadSessionHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid docId
    )
    {
        var doc = new CandidateDocument
        {
            Id = docId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            DocumentMediaId = "/api/files/hrms-candidate-docs/test.pdf",
            FileName = "test.pdf",
            Title = "CV",
        };
        return new(
            CandidateRepoReturning(candidate, document: doc),
            _enc,
            Substitute.For<IDownloadService>(),
            _l,
            caller
        );
    }

    private GetCandidateDocumentFileQueryHandler BuildDownloadFileHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid docId
    )
    {
        var doc = new CandidateDocument
        {
            Id = docId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            DocumentMediaId = "/api/files/hrms-candidate-docs/test.pdf",
            FileName = "test.pdf",
            Title = "CV",
        };
        return new(
            CandidateRepoReturning(candidate, document: doc),
            _enc,
            Substitute.For<IDownloadService>(),
            _l,
            caller
        );
    }

    private DeleteCandidateDocumentCommandHandler BuildDeleteDocumentHandler(
        ICurrentUser caller,
        Candidate candidate,
        Guid docId
    )
    {
        var doc = new CandidateDocument
        {
            Id = docId,
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            DocumentMediaId = "/api/files/hrms-candidate-docs/test.pdf",
            FileName = "test.pdf",
            Title = "CV",
        };
        return new(
            CandidateRepoReturning(candidate, document: doc),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );
    }

    private ConvertCandidateToEmployeeCommandHandler BuildConvertHandler(
        ICurrentUser caller,
        Candidate candidate
    ) =>
        new(
            CandidateRepoReturning(candidate),
            Substitute.For<IStaffMemberCreationService>(),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _l,
            caller
        );
}
