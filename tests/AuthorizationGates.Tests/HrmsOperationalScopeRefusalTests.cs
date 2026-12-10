using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Abstractions;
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

/// <summary>
/// Proves fail-closed intra-tenant operational branch isolation across sensitive HRMS query handlers,
/// staff assignments, document downloads, compensation, payroll, and null-branch assignments.
/// </summary>
public sealed class HrmsOperationalScopeRefusalTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedBranchId = Guid.NewGuid();
    private readonly Guid _forbiddenBranchId = Guid.NewGuid();
    private readonly FakeIdEncryptionService _enc = new();
    private readonly SecureIdMapper _ids;
    private readonly PassthroughLocalizer _l = new();
    private readonly IOperationalScopeAccessResolver _branchAResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public HrmsOperationalScopeRefusalTests()
    {
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));

        _branchAResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _allowedBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _forbiddenBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .GetAccessibleBranchIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var requested = ci.Arg<IReadOnlyCollection<Guid>>();
                return requested.Contains(_allowedBranchId)
                    ? new[] { _allowedBranchId }
                    : Array.Empty<Guid>();
            });
    }

    private StaffMember NewStaff(Guid? homeBranchId, Guid? identityUserId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstName = "Branch",
            LastName = "Staff",
            EmployeeCode = "EMP-9001",
            HomeBranchId = homeBranchId,
            IdentityUserId = identityUserId,
            IsActive = true,
            HireDate = DateTime.UtcNow,
        };

    private static IStaffMemberRepository StaffRepo(params StaffMember[] staffRows)
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        foreach (var staff in staffRows)
        {
            repo.GetByIdAsync(staff.Id, Arg.Any<CancellationToken>()).Returns(staff);
        }

        repo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var ids = ci.Arg<IEnumerable<Guid>>().ToHashSet();
                return staffRows.Where(s => ids.Contains(s.Id)).ToList();
            });
        repo.GetDistinctHomeBranchIdsAsync(Arg.Any<CancellationToken>())
            .Returns(
                staffRows
                    .Where(s => s.HomeBranchId.HasValue)
                    .Select(s => s.HomeBranchId!.Value)
                    .Distinct()
                    .ToList()
            );
        return repo;
    }

    private ICurrentUser BranchACaller(params string[] permissions) =>
        FakeCurrentUser.Authenticated().ForTenant(_tenantId).WithPermissions(permissions);

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffMemberByIdQueryHandler),
        "Refuses unassigned (null HomeBranchId) and cross-branch staff reads for branch-restricted callers"
    )]
    public async Task GetStaffMemberById_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetStaffMemberByIdQueryHandler(
            StaffRepo(branchBStaff, unassignedStaff),
            _enc,
            _ids,
            _l,
            currentUser: BranchACaller("staff-members.view"),
            scopeResolver: _branchAResolver
        );

        var resB = await handler.Handle(
            new GetStaffMemberByIdQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetStaffMemberByIdQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffCompensationQueryHandler),
        "Refuses cross-branch and unassigned-branch compensation summary reads"
    )]
    public async Task GetStaffCompensation_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetStaffCompensationQueryHandler(
            Substitute.For<ICompensationRecordRepository>(),
            StaffRepo(branchBStaff, unassignedStaff),
            Substitute.For<IEmploymentContractRepository>(),
            _enc,
            _ids,
            BranchACaller("compensation.view"),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new GetStaffCompensationQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetStaffCompensationQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffCompensationComponentsQueryHandler),
        "Refuses cross-branch and unassigned-branch compensation components reads"
    )]
    public async Task GetStaffCompensationComponents_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetStaffCompensationComponentsQueryHandler(
            Substitute.For<ICompensationComponentRepository>(),
            StaffRepo(branchBStaff, unassignedStaff),
            _enc,
            _ids,
            BranchACaller("compensation-components.view"),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new GetStaffCompensationComponentsQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetStaffCompensationComponentsQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCompensationHistoryQueryHandler),
        "Refuses cross-branch and unassigned-branch compensation history reads"
    )]
    public async Task GetCompensationHistory_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetCompensationHistoryQueryHandler(
            Substitute.For<ICompensationRecordRepository>(),
            StaffRepo(branchBStaff, unassignedStaff),
            _enc,
            _ids,
            BranchACaller("compensation.view"),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new GetCompensationHistoryQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetCompensationHistoryQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCompensationComponentsSummaryQueryHandler),
        "Refuses cross-branch and unassigned-branch compensation component summary reads"
    )]
    public async Task GetCompensationComponentsSummary_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetCompensationComponentsSummaryQueryHandler(
            Substitute.For<ICompensationComponentRepository>(),
            StaffRepo(branchBStaff, unassignedStaff),
            _enc,
            _ids,
            BranchACaller("compensation-components.view"),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new GetCompensationComponentsSummaryQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetCompensationComponentsSummaryQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffDocumentsByStaffMemberQueryHandler),
        "Refuses cross-branch and unassigned-branch staff document listing even with confidential permission"
    )]
    public async Task GetStaffDocuments_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var handler = new GetStaffDocumentsByStaffMemberQueryHandler(
            StaffRepo(branchBStaff, unassignedStaff),
            Substitute.For<IStaffDocumentRepository>(),
            _enc,
            _ids,
            BranchACaller("employee-documents.view", "employee-documents.view-confidential"),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(_enc.Encrypt(unassignedStaff.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateStaffDocumentDownloadSessionCommandHandler),
        "Refuses cross-branch and unassigned-branch staff document download session creation"
    )]
    public async Task CreateStaffDocumentDownloadSession_ShouldRefuse_CrossBranchAndUnassignedNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var docB = new StaffDocument
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = branchBStaff.Id,
            DocumentMediaId = "media-b",
            FileName = "b.pdf",
            IsConfidential = false,
        };
        var docNull = new StaffDocument
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = unassignedStaff.Id,
            DocumentMediaId = "media-null",
            FileName = "null.pdf",
            IsConfidential = true,
        };
        var docRepo = Substitute.For<IStaffDocumentRepository>();
        docRepo.GetByIdAsync(docB.Id, Arg.Any<CancellationToken>()).Returns(docB);
        docRepo.GetByIdAsync(docNull.Id, Arg.Any<CancellationToken>()).Returns(docNull);
        var downloads = Substitute.For<IDownloadService>();

        var handler = new CreateStaffDocumentDownloadSessionCommandHandler(
            docRepo,
            StaffRepo(branchBStaff, unassignedStaff),
            _enc,
            downloads,
            BranchACaller(
                "employee-documents.view",
                "employee-documents.view-confidential",
                "personal-records.view-sensitive"
            ),
            _branchAResolver
        );

        var resB = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(_enc.Encrypt(docB.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(_enc.Encrypt(docNull.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
        await downloads
            .DidNotReceiveWithAnyArgs()
            .CreateDownloadSessionAsync(default!, default, default);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPayrollRunsQueryHandler),
        "Refuses payroll run list queries unless the caller holds tenant-wide operational scope"
    )]
    public async Task GetPayrollRuns_ShouldRefuse_BranchRestrictedCallerWithoutTenantWideScope()
    {
        var handler = new GetPayrollRunsQueryHandler(
            Substitute.For<IPayrollRunRepository>(),
            BranchACaller("payroll.view", "payroll.view-sensitive"),
            _enc,
            _branchAResolver
        );

        var res = await handler.Handle(new GetPayrollRunsQuery(), CancellationToken.None);

        res.IsSuccess.Should().BeFalse();
        res.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPayrollRunByIdQueryHandler),
        "Refuses payroll run detail queries unless the caller holds tenant-wide operational scope"
    )]
    public async Task GetPayrollRunById_ShouldRefuse_BranchRestrictedCallerWithoutTenantWideScope()
    {
        var run = new PayrollRun { Id = Guid.NewGuid(), TenantId = _tenantId };
        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetByIdAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);

        var handler = new GetPayrollRunByIdQueryHandler(
            repo,
            BranchACaller("payroll.view", "payroll.view-sensitive"),
            _enc,
            _branchAResolver
        );

        var res = await handler.Handle(
            new GetPayrollRunByIdQuery(_enc.Encrypt(run.Id)),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeFalse();
        res.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmployeePayslipQueryHandler),
        "Refuses cross-branch and unassigned-branch employee payslip reads while preserving self-service payslip access"
    )]
    public async Task GetEmployeePayslip_ShouldRefuse_CrossBranchAndNullBranch_WhileAllowingSelf()
    {
        var callerUserId = Guid.NewGuid();
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var selfStaff = NewStaff(_allowedBranchId, callerUserId);

        var resBEntity = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = branchBStaff.Id,
            StaffMember = branchBStaff,
        };
        var resNullEntity = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = unassignedStaff.Id,
            StaffMember = unassignedStaff,
        };
        var selfEntity = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = selfStaff.Id,
            StaffMember = selfStaff,
        };

        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetEmployeeResultByIdAsync(resBEntity.Id, Arg.Any<CancellationToken>())
            .Returns(resBEntity);
        repo.GetEmployeeResultByIdAsync(resNullEntity.Id, Arg.Any<CancellationToken>())
            .Returns(resNullEntity);
        repo.GetEmployeeResultByIdAsync(selfEntity.Id, Arg.Any<CancellationToken>())
            .Returns(selfEntity);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(callerUserId)
            .WithPermissions("payroll.view", "payroll.view-sensitive");
        var handler = new GetEmployeePayslipQueryHandler(repo, caller, _enc, _branchAResolver);

        var resB = await handler.Handle(
            new GetEmployeePayslipQuery(
                _enc.Encrypt(resBEntity.PayrollRunId),
                _enc.Encrypt(resBEntity.Id)
            ),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetEmployeePayslipQuery(
                _enc.Encrypt(resNullEntity.PayrollRunId),
                _enc.Encrypt(resNullEntity.Id)
            ),
            CancellationToken.None
        );
        var resSelf = await handler.Handle(
            new GetEmployeePayslipQuery(
                _enc.Encrypt(selfEntity.PayrollRunId),
                _enc.Encrypt(selfEntity.Id)
            ),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Code.Should().Be("PayslipForbidden");
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Code.Should().Be("PayslipForbidden");
        resSelf.IsSuccess.Should().BeTrue();
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmployeePayrollBreakdownQueryHandler),
        "Refuses cross-branch and unassigned-branch payroll breakdown reads"
    )]
    public async Task GetEmployeePayrollBreakdown_ShouldRefuse_CrossBranchAndNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var resBEntity = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = branchBStaff.Id,
        };
        var resNullEntity = new PayrollEmployeeResult
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollRunId = Guid.NewGuid(),
            StaffMemberId = unassignedStaff.Id,
        };

        var repo = Substitute.For<IPayrollRunRepository>();
        repo.GetEmployeeResultByIdAsync(resBEntity.Id, Arg.Any<CancellationToken>())
            .Returns(resBEntity);
        repo.GetEmployeeResultByIdAsync(resNullEntity.Id, Arg.Any<CancellationToken>())
            .Returns(resNullEntity);

        var handler = new GetEmployeePayrollBreakdownQueryHandler(
            repo,
            BranchACaller("payroll.view", "payroll.view-sensitive"),
            _enc,
            _branchAResolver,
            StaffRepo(branchBStaff, unassignedStaff)
        );

        var resB = await handler.Handle(
            new GetEmployeePayrollBreakdownQuery(_enc.Encrypt(resBEntity.Id)),
            CancellationToken.None
        );
        var resNull = await handler.Handle(
            new GetEmployeePayrollBreakdownQuery(_enc.Encrypt(resNullEntity.Id)),
            CancellationToken.None
        );

        resB.IsSuccess.Should().BeFalse();
        resB.Error.Type.Should().Be(ErrorType.Forbidden);
        resNull.IsSuccess.Should().BeFalse();
        resNull.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEmploymentContractsByStaffMemberQueryHandler),
        "Refuses cross-branch and unassigned-branch employment contract lists by staff member"
    )]
    [AuthorizationRefusal(
        typeof(GetEmploymentContractByIdQueryHandler),
        "Refuses cross-branch and unassigned-branch employment contract detail reads"
    )]
    public async Task EmploymentContracts_ShouldRefuse_CrossBranchAndNullBranch()
    {
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var contractB = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = branchBStaff.Id,
        };
        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        contractRepo.GetByIdAsync(contractB.Id, Arg.Any<CancellationToken>()).Returns(contractB);
        var staffRepo = StaffRepo(branchBStaff);
        var caller = BranchACaller("employment-contracts.view");

        var listHandler = new GetEmploymentContractsByStaffMemberQueryHandler(
            staffRepo,
            contractRepo,
            _enc,
            _ids,
            caller,
            _branchAResolver
        );
        var detailHandler = new GetEmploymentContractByIdQueryHandler(
            contractRepo,
            _enc,
            _ids,
            caller,
            staffRepo,
            _branchAResolver
        );

        var listRes = await listHandler.Handle(
            new GetEmploymentContractsByStaffMemberQuery(_enc.Encrypt(branchBStaff.Id)),
            CancellationToken.None
        );
        var detailRes = await detailHandler.Handle(
            new GetEmploymentContractByIdQuery(_enc.Encrypt(contractB.Id)),
            CancellationToken.None
        );

        listRes.IsSuccess.Should().BeFalse();
        listRes.Error.Type.Should().Be(ErrorType.Forbidden);
        detailRes.IsSuccess.Should().BeFalse();
        detailRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffAssignmentByIdQueryHandler),
        "TENANT_ACCESS_DENIED and branch scope refuse null-tenant, cross-tenant, and cross-branch staff assignment reads"
    )]
    public async Task GetStaffAssignmentById_ShouldRefuse_UnauthorizedTenantAndBranch()
    {
        var branchAStaff = NewStaff(_allowedBranchId);
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var assignmentB = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _enc.Encrypt(branchBStaff.Id),
            OrganizationUnitId = _enc.Encrypt(_forbiddenBranchId),
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        var assignmentForeignTenant = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StaffMemberId = branchAStaff.Id.ToString(),
            OrganizationUnitId = _allowedBranchId.ToString(),
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };

        var assignRepo = Substitute.For<IStaffAssignmentRepository>();
        assignRepo.GetByIdAsync(assignmentB.Id, Arg.Any<CancellationToken>()).Returns(assignmentB);
        assignRepo
            .GetByIdAsync(assignmentForeignTenant.Id, Arg.Any<CancellationToken>())
            .Returns(assignmentForeignTenant);

        var staffRepo = StaffRepo(branchAStaff, branchBStaff);

        var nullTenantHandler = new GetStaffAssignmentByIdQueryHandler(
            assignRepo,
            _enc,
            _ids,
            _l,
            staffRepo,
            FakeCurrentUser.Authenticated(),
            _branchAResolver
        );
        var branchAHandler = new GetStaffAssignmentByIdQueryHandler(
            assignRepo,
            _enc,
            _ids,
            _l,
            staffRepo,
            BranchACaller("staff-assignments.view"),
            _branchAResolver
        );

        var nullRes = await nullTenantHandler.Handle(
            new GetStaffAssignmentByIdQuery(_enc.Encrypt(assignmentB.Id)),
            CancellationToken.None
        );
        var foreignRes = await branchAHandler.Handle(
            new GetStaffAssignmentByIdQuery(_enc.Encrypt(assignmentForeignTenant.Id)),
            CancellationToken.None
        );
        var crossBranchRes = await branchAHandler.Handle(
            new GetStaffAssignmentByIdQuery(_enc.Encrypt(assignmentB.Id)),
            CancellationToken.None
        );

        nullRes.IsSuccess.Should().BeFalse();
        nullRes.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        foreignRes.IsSuccess.Should().BeFalse();
        foreignRes.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        crossBranchRes.IsSuccess.Should().BeFalse();
        crossBranchRes.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetStaffAssignmentsQueryHandler),
        "TENANT_ACCESS_DENIED refuses null-tenant callers and operational scope excludes Branch B / unassigned staff assignments"
    )]
    public async Task GetStaffAssignments_ShouldRefuse_NullTenantAndFilterOutCrossBranchAssignments()
    {
        var branchAStaff = NewStaff(_allowedBranchId);
        var branchBStaff = NewStaff(_forbiddenBranchId);
        var unassignedStaff = NewStaff(null);
        var assignmentA = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _enc.Encrypt(branchAStaff.Id),
            OrganizationUnitId = _enc.Encrypt(_allowedBranchId),
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        var assignmentB = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = branchBStaff.Id.ToString(),
            OrganizationUnitId = _forbiddenBranchId.ToString(),
            AssignmentType = "Secondary",
            ValidFrom = DateTime.UtcNow,
        };
        var assignmentNull = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _enc.Encrypt(unassignedStaff.Id),
            OrganizationUnitId = "hq",
            AssignmentType = "HQ",
            ValidFrom = DateTime.UtcNow,
        };

        var assignRepo = Substitute.For<IStaffAssignmentRepository>();
        assignRepo
            .GetOrderedAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { assignmentA, assignmentB, assignmentNull });

        var staffRepo = StaffRepo(branchAStaff, branchBStaff, unassignedStaff);

        var nullTenantHandler = new GetStaffAssignmentsQueryHandler(
            assignRepo,
            _ids,
            staffRepository: staffRepo,
            idEncryption: _enc,
            currentUser: FakeCurrentUser.Authenticated(),
            scopeResolver: _branchAResolver
        );
        var branchAHandler = new GetStaffAssignmentsQueryHandler(
            assignRepo,
            _ids,
            staffRepository: staffRepo,
            idEncryption: _enc,
            currentUser: BranchACaller("staff-assignments.view"),
            scopeResolver: _branchAResolver
        );

        var nullRes = await nullTenantHandler.Handle(
            new GetStaffAssignmentsQuery(),
            CancellationToken.None
        );
        var branchARes = await branchAHandler.Handle(
            new GetStaffAssignmentsQuery(),
            CancellationToken.None
        );

        nullRes.IsSuccess.Should().BeFalse();
        nullRes.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
        branchARes.IsSuccess.Should().BeTrue();
        branchARes.Value.TotalCount.Should().Be(1);
        branchARes.Value.Items.Should().ContainSingle();
        branchARes.Value.Items[0].Id.Should().Be(_enc.Encrypt(assignmentA.Id));
    }
}
