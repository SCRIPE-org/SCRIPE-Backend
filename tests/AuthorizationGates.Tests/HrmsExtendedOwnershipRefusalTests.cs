using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.Commands.StaffDocuments;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Application.Queries.Compensation;
using Hrms.Application.Queries.Payroll;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class HrmsExtendedOwnershipRefusalTests
{
    private readonly FakeIdEncryptionService _enc = new();
    private readonly SecureIdMapper _ids;

    public HrmsExtendedOwnershipRefusalTests()
    {
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));
    }

    private static StaffMember NewStaff(Guid? tenantId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId ?? Guid.NewGuid(),
            FirstName = "Omar",
            LastName = "Khaled",
            EmployeeCode = "EMP-00010",
            HireDate = DateTime.UtcNow,
        };

    private static IStaffMemberRepository StaffRepoReturning(StaffMember staff)
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetByIdAsync(staff.Id, Arg.Any<CancellationToken>()).Returns(staff);
        return repo;
    }

    // ── Staff Documents & Payslip Refusal Gates ──────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateStaffDocumentDownloadSessionCommandHandler),
        "TENANT_ACCESS_DENIED and ConfidentialDocumentAccessDenied refuse null-tenant/unauthorized callers downloading staff documents"
    )]
    public async Task CreateStaffDocumentDownloadSession_ShouldRefuse_WhenNullTenantAndWhenConfidentialUnauthorized()
    {
        var tenantId = Guid.NewGuid();
        var staff = NewStaff(tenantId);
        var doc = new StaffDocument
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff.Id,
            Title = "ID Card",
            DocumentMediaId = "media-1",
            FileName = "id.pdf",
            IsConfidential = true,
        };
        var docRepo = Substitute.For<IStaffDocumentRepository>();
        docRepo.GetByIdAsync(doc.Id, Arg.Any<CancellationToken>()).Returns(doc);

        var nullTenantCaller = FakeCurrentUser.Authenticated();
        var handler1 = new CreateStaffDocumentDownloadSessionCommandHandler(
            docRepo,
            StaffRepoReturning(staff),
            _enc,
            Substitute.For<IDownloadService>(),
            nullTenantCaller
        );
        var res1 = await handler1.Handle(
            new CreateStaffDocumentDownloadSessionCommand(doc.Id.ToString()),
            CancellationToken.None
        );
        res1.IsSuccess.Should().BeFalse();
        res1.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);

        var unauthorizedSameTenant = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var scopeAllowingBranch = Substitute.For<IOperationalScopeAccessResolver>();
        scopeAllowingBranch
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var handler2 = new CreateStaffDocumentDownloadSessionCommandHandler(
            docRepo,
            StaffRepoReturning(staff),
            _enc,
            Substitute.For<IDownloadService>(),
            unauthorizedSameTenant,
            scopeAllowingBranch
        );
        var res2 = await handler2.Handle(
            new CreateStaffDocumentDownloadSessionCommand(doc.Id.ToString()),
            CancellationToken.None
        );
        res2.IsSuccess.Should().BeFalse();
        res2.Error.Code.Should().Be("ConfidentialDocumentAccessDenied");
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmployeePayslipQueryHandler),
        "TENANT_ACCESS_DENIED and PayslipForbidden refuse null-tenant/unauthorized callers reading an employee payslip"
    )]
    public async Task GetEmployeePayslip_ShouldRefuse_WhenNullTenantOrUnauthorized()
    {
        var tenantId = Guid.NewGuid();
        var staff = NewStaff(tenantId);
        var empResult = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = staff.Id,
            StaffMember = staff,
        };
        var runRepo = Substitute.For<IPayrollRunRepository>();
        runRepo
            .GetEmployeeResultByIdAsync(empResult.Id, Arg.Any<CancellationToken>())
            .Returns(empResult);

        var nullTenantCaller = FakeCurrentUser.Authenticated();
        var handler1 = new GetEmployeePayslipQueryHandler(runRepo, nullTenantCaller, _enc);
        var res1 = await handler1.Handle(
            new GetEmployeePayslipQuery(empResult.PayrollRunId.ToString(), empResult.Id.ToString()),
            CancellationToken.None
        );
        res1.IsSuccess.Should().BeFalse();
        res1.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);

        var sameTenantOtherUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var handler2 = new GetEmployeePayslipQueryHandler(runRepo, sameTenantOtherUser, _enc);
        var res2 = await handler2.Handle(
            new GetEmployeePayslipQuery(empResult.PayrollRunId.ToString(), empResult.Id.ToString()),
            CancellationToken.None
        );
        res2.IsSuccess.Should().BeFalse();
        res2.Error.Code.Should().Be("PayslipForbidden");
    }

    // ── Personal Records, Staff Documents & Employment Contracts Ownership Gates

    [Fact]
    [AuthorizationRefusal(
        typeof(UpsertStaffPersonalRecordCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller upserting a personal record unless SuperAdmin"
    )]
    public async Task UpsertStaffPersonalRecord_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new UpsertStaffPersonalRecordCommandHandler(
            StaffRepoReturning(staff),
            Substitute.For<IStaffPersonalRecordRepository>(),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );
        var res = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(staff.Id.ToString(), req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffPersonalRecordQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading a personal record unless SuperAdmin"
    )]
    public async Task GetStaffPersonalRecord_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetStaffPersonalRecordQueryHandler(
            StaffRepoReturning(staff),
            Substitute.For<IStaffPersonalRecordRepository>(),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetStaffPersonalRecordQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffDocumentsByStaffMemberQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller listing staff documents unless SuperAdmin"
    )]
    public async Task GetStaffDocumentsByStaffMember_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetStaffDocumentsByStaffMemberQueryHandler(
            StaffRepoReturning(staff),
            Substitute.For<IStaffDocumentRepository>(),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmploymentContractByIdQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading an employment contract unless SuperAdmin"
    )]
    public async Task GetEmploymentContractById_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var contract = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
        };
        var repo = Substitute.For<IEmploymentContractRepository>();
        repo.GetByIdAsync(contract.Id, Arg.Any<CancellationToken>()).Returns(contract);

        var handler = new GetEmploymentContractByIdQueryHandler(
            repo,
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetEmploymentContractByIdQuery(contract.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmploymentContractsByStaffMemberQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller listing employee contracts unless SuperAdmin"
    )]
    public async Task GetEmploymentContractsByStaffMember_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetEmploymentContractsByStaffMemberQueryHandler(
            StaffRepoReturning(staff),
            Substitute.For<IEmploymentContractRepository>(),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetEmploymentContractsByStaffMemberQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    // ── Compensation Ownership Gates ─────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(RegisterCompensationRateCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller registering compensation unless SuperAdmin"
    )]
    public async Task RegisterCompensationRate_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new RegisterCompensationRateCommandHandler(
            Substitute.For<ICompensationRecordRepository>(),
            StaffRepoReturning(staff),
            Substitute.For<IEmploymentContractRepository>(),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new RegisterCompensationRequest(
            staff.Id.ToString(),
            WageBasis.Monthly,
            10000m,
            EffectiveFrom: new DateOnly(2026, 1, 1)
        );
        var res = await handler.Handle(
            new RegisterCompensationRateCommand(req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateCompensationRateCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating compensation rate unless SuperAdmin"
    )]
    public async Task UpdateCompensationRate_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var record = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
        };
        var repo = Substitute.For<ICompensationRecordRepository>();
        repo.GetByIdAsync(record.Id, Arg.Any<CancellationToken>()).Returns(record);

        var handler = new UpdateCompensationRateCommandHandler(
            repo,
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new UpdateCompensationRequest(
            WageBasis.Monthly,
            12000m,
            EffectiveFrom: new DateOnly(2026, 1, 1)
        );
        var res = await handler.Handle(
            new UpdateCompensationRateCommand(record.Id.ToString(), req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateCompensationComponentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller creating a compensation component unless SuperAdmin"
    )]
    public async Task CreateCompensationComponent_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new CreateCompensationComponentCommandHandler(
            Substitute.For<ICompensationComponentRepository>(),
            StaffRepoReturning(staff),
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new CreateCompensationComponentRequest(
            staff.Id.ToString(),
            CompensationComponentCategory.Allowance,
            CompensationComponentFrequency.MonthlyRecurring,
            "Transport",
            Amount: 500m,
            EffectiveFrom: new DateOnly(2026, 1, 1)
        );
        var res = await handler.Handle(
            new CreateCompensationComponentCommand(req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateCompensationComponentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a compensation component unless SuperAdmin"
    )]
    public async Task UpdateCompensationComponent_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var comp = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
        };
        var repo = Substitute.For<ICompensationComponentRepository>();
        repo.GetByIdAsync(comp.Id, Arg.Any<CancellationToken>()).Returns(comp);

        var handler = new UpdateCompensationComponentCommandHandler(
            repo,
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new UpdateCompensationComponentRequest(
            "Transport",
            null,
            600m,
            "EGP",
            new DateOnly(2026, 1, 1),
            null,
            false,
            false,
            CompensationComponentStatus.Active
        );
        var res = await handler.Handle(
            new UpdateCompensationComponentCommand(comp.Id.ToString(), req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ReviseCompensationComponentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller revising a compensation component unless SuperAdmin"
    )]
    public async Task ReviseCompensationComponent_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var comp = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
            Status = CompensationComponentStatus.Active,
        };
        var repo = Substitute.For<ICompensationComponentRepository>();
        repo.GetByIdAsync(comp.Id, Arg.Any<CancellationToken>()).Returns(comp);

        var handler = new ReviseCompensationComponentCommandHandler(
            repo,
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var req = new ReviseCompensationComponentRequest(800m, "EGP", new DateOnly(2026, 12, 1));
        var res = await handler.Handle(
            new ReviseCompensationComponentCommand(comp.Id.ToString(), req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CancelCompensationComponentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller cancelling a compensation component unless SuperAdmin"
    )]
    public async Task CancelCompensationComponent_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var comp = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
        };
        var repo = Substitute.For<ICompensationComponentRepository>();
        repo.GetByIdAsync(comp.Id, Arg.Any<CancellationToken>()).Returns(comp);

        var handler = new CancelCompensationComponentCommandHandler(
            repo,
            _enc,
            Substitute.For<IHrmsUnitOfWork>(),
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new CancelCompensationComponentCommand(
                comp.Id.ToString(),
                new CancelCompensationComponentRequest("Revoked")
            ),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffCompensationQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading employee compensation unless SuperAdmin"
    )]
    public async Task GetStaffCompensation_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetStaffCompensationQueryHandler(
            Substitute.For<ICompensationRecordRepository>(),
            StaffRepoReturning(staff),
            Substitute.For<IEmploymentContractRepository>(),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetStaffCompensationQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCompensationHistoryQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading compensation history unless SuperAdmin"
    )]
    public async Task GetCompensationHistory_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetCompensationHistoryQueryHandler(
            Substitute.For<ICompensationRecordRepository>(),
            StaffRepoReturning(staff),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetCompensationHistoryQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffCompensationComponentsQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller listing compensation components unless SuperAdmin"
    )]
    public async Task GetStaffCompensationComponents_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetStaffCompensationComponentsQueryHandler(
            Substitute.For<ICompensationComponentRepository>(),
            StaffRepoReturning(staff),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetStaffCompensationComponentsQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCompensationComponentsSummaryQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading compensation component summary unless SuperAdmin"
    )]
    public async Task GetCompensationComponentsSummary_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var staff = NewStaff();
        var handler = new GetCompensationComponentsSummaryQueryHandler(
            Substitute.For<ICompensationComponentRepository>(),
            StaffRepoReturning(staff),
            _enc,
            _ids,
            FakeCurrentUser.Authenticated()
        );

        var res = await handler.Handle(
            new GetCompensationComponentsSummaryQuery(staff.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    // ── Payroll Run & Breakdown Ownership Gates ──────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(FinalizePayrollRunCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller finalizing a payroll run unless SuperAdmin"
    )]
    public async Task FinalizePayrollRun_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var run = new PayrollRun
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Status = PayrollRunStatus.Draft,
        };
        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetByIdAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        var handler = new FinalizePayrollRunCommandHandler(
            repo,
            Substitute.For<IHrmsUnitOfWork>(),
            FakeCurrentUser.Authenticated(),
            _enc
        );
        var res = await handler.Handle(
            new FinalizePayrollRunCommand(run.Id.ToString(), new FinalizePayrollRunRequest()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RecordPayrollPaymentReferenceCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller recording payroll payment reference unless SuperAdmin"
    )]
    public async Task RecordPayrollPaymentReference_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var run = new PayrollRun
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Status = PayrollRunStatus.Finalized,
        };
        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetByIdAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        var handler = new RecordPayrollPaymentReferenceCommandHandler(
            repo,
            Substitute.For<IHrmsUnitOfWork>(),
            FakeCurrentUser.Authenticated(),
            _enc
        );
        var res = await handler.Handle(
            new RecordPayrollPaymentReferenceCommand(
                run.Id.ToString(),
                new RecordPayrollPaymentReferenceRequest("REF-1", "BankTransfer")
            ),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPayrollRunByIdQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading a payroll run unless SuperAdmin"
    )]
    public async Task GetPayrollRunById_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var run = new PayrollRun { Id = Guid.NewGuid(), TenantId = Guid.NewGuid() };
        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetByIdAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        var handler = new GetPayrollRunByIdQueryHandler(
            repo,
            FakeCurrentUser.Authenticated(),
            _enc
        );
        var res = await handler.Handle(
            new GetPayrollRunByIdQuery(run.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmployeePayrollBreakdownQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading an employee payroll breakdown unless SuperAdmin"
    )]
    public async Task GetEmployeePayrollBreakdown_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var empResult = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = Guid.NewGuid(),
        };
        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetEmployeeResultByIdAsync(empResult.Id, Arg.Any<CancellationToken>())
            .Returns(empResult);

        var handler = new GetEmployeePayrollBreakdownQueryHandler(
            repo,
            FakeCurrentUser.Authenticated(),
            _enc
        );
        var res = await handler.Handle(
            new GetEmployeePayrollBreakdownQuery(empResult.Id.ToString()),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }
}
