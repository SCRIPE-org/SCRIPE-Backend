using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.DailyWages;
using Hrms.Application.Commands.EndOfService;
using Hrms.Application.Common;
using Hrms.Application.Queries.Statutory;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class ContractingScopeClosureTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly Dictionary<string, Guid> _idMap = new();

    public ContractingScopeClosureTests()
    {
        _user.TenantId.Returns(_tenantId);
        _user.EffectiveTenantId.Returns(_tenantId);
        _user.Id.Returns(_userId);
        _user.Username.Returns("qa-tester");
        _user.Roles.Returns(Array.Empty<string>());
        _user.HasPermission(Arg.Any<string>()).Returns(true);
        _enc.Encrypt(Arg.Any<Guid>())
            .Returns(ci =>
            {
                var g = ci.Arg<Guid>();
                var k = $"enc_{g:N}";
                _idMap[k] = g;
                return k;
            });
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                return _idMap.TryGetValue(s, out var g) ? g : Guid.TryParse(s, out var p) ? p : null;
            });
        _uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
    }

    [Fact]
    public void EgyptianOvertimeCalculator_ShouldApplyStatutoryMultipliers()
    {
        // Monthly 24,000 EGP => hourly = 24000 / 30 / 8 = 100 EGP/hr; 2 hours = 120 mins
        Assert.Equal(270.00m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Monthly, 24000m, 120, EgyptianOvertimeCategory.Daytime));
        Assert.Equal(340.00m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Monthly, 24000m, 120, EgyptianOvertimeCategory.Nighttime));
        Assert.Equal(400.00m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Monthly, 24000m, 120, EgyptianOvertimeCategory.WeeklyRestDay));
        Assert.Equal(400.00m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Monthly, 24000m, 120, EgyptianOvertimeCategory.PublicHoliday));

        // Daily 800 EGP => hourly = 100 EGP/hr
        Assert.Equal(135.00m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Daily, 800m, 60, EgyptianOvertimeCategory.Daytime));
        Assert.Equal(0m, EgyptianOvertimeCalculator.CalculatePay(WageBasis.Monthly, 24000m, 0, EgyptianOvertimeCategory.Daytime));
    }

    [Fact]
    public void GrossEarningsCalculator_ShouldAutoPriceCategorizedOvertime_AndPreserveLegacyFallback()
    {
        var start = new DateOnly(2026, 12, 1);
        var end = new DateOnly(2026, 12, 31);
        var staff = new StaffMember { Id = Guid.NewGuid(), TenantId = _tenantId, EmployeeCode = "EMP-OT1", FullName = "OT Worker" };
        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staff.Id,
            WageBasis = WageBasis.Monthly,
            BaseRate = 24000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
        };

        var categorizedAttendance = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staff.Id,
            Date = new DateOnly(2026, 12, 5),
            Status = AttendanceStatus.Present,
            IsOvertimeApproved = true,
            ApprovedOvertimeMinutes = 120,
            OvertimeCategory = EgyptianOvertimeCategory.Daytime,
            OvertimeMultiplier = 1.35m,
        };

        var calc = new GrossEarningsCalculator();
        var resCat = calc.Calculate(staff, [comp], [], [categorizedAttendance], start, end, Guid.NewGuid());
        Assert.Contains(resCat.LineItems, l => l.LineType == PayrollLineType.Overtime && l.Amount == 270.00m && !l.IsPendingReview);

        var legacyAttendance = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = staff.Id,
            Date = new DateOnly(2026, 12, 6),
            Status = AttendanceStatus.Present,
            IsOvertimeApproved = true,
            ApprovedOvertimeMinutes = 60,
            OvertimeCategory = EgyptianOvertimeCategory.None,
        };

        var resLegacy = calc.Calculate(staff, [comp], [], [legacyAttendance], start, end, Guid.NewGuid());
        Assert.Contains(resLegacy.LineItems, l => l.LineType == PayrollLineType.Overtime && l.IsPendingReview);
    }

    [Fact]
    public async Task SiteScopeHelper_ShouldDenyUnassignedForeman_AndAllowAssignedOrAllSitesPermission()
    {
        var project = new HrmsProject { Id = Guid.NewGuid(), TenantId = _tenantId, Code = "PRJ-1", Name = "Tower A" };
        var site = new ConstructionSite { Id = Guid.NewGuid(), TenantId = _tenantId, ProjectId = project.Id, Project = project, Code = "ST-1", Name = "Site 1" };
        var foreman = new StaffMember { Id = Guid.NewGuid(), TenantId = _tenantId, IdentityUserId = _userId, EmployeeCode = "EMP-F1", FullName = "Foreman" };

        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();

        siteRepo.GetByIdAsync(site.Id, Arg.Any<CancellationToken>()).Returns(site);
        staffRepo.GetByIdentityUserIdAsync(_tenantId, _userId, Arg.Any<CancellationToken>()).Returns(foreman);
        assignRepo.ListAsync(project.Id, null, null, true, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ProjectStaffAssignment>());

        var restrictedUser = Substitute.For<ICurrentUser>();
        restrictedUser.TenantId.Returns(_tenantId);
        restrictedUser.Id.Returns(_userId);
        restrictedUser.Roles.Returns(Array.Empty<string>());
        restrictedUser.HasPermission(HrmsSiteScopeHelper.ManageAllSitesPermission).Returns(false);

        var denied = await HrmsSiteScopeHelper.EnsureCanAccessSiteAsync(site.Id, restrictedUser, siteRepo, assignRepo, staffRepo);
        Assert.True(denied.IsFailure);
        Assert.Equal("SiteAccessDenied", denied.Error.Code);

        // Now assign foreman to site
        assignRepo.ListAsync(project.Id, null, null, true, Arg.Any<CancellationToken>())
            .Returns([new ProjectStaffAssignment { ProjectId = project.Id, ConstructionSiteId = site.Id, StaffMemberId = foreman.Id, IsActive = true }]);

        var allowed = await HrmsSiteScopeHelper.EnsureCanAccessSiteAsync(site.Id, restrictedUser, siteRepo, assignRepo, staffRepo);
        Assert.True(allowed.IsSuccess);

        // All-sites permission bypasses assignment check
        assignRepo.ListAsync(project.Id, null, null, true, Arg.Any<CancellationToken>()).Returns(Array.Empty<ProjectStaffAssignment>());
        var adminUser = Substitute.For<ICurrentUser>();
        adminUser.TenantId.Returns(_tenantId);
        adminUser.HasPermission(HrmsSiteScopeHelper.ManageAllSitesPermission).Returns(true);
        adminUser.Roles.Returns(Array.Empty<string>());
        var adminAllowed = await HrmsSiteScopeHelper.EnsureCanAccessSiteAsync(site.Id, adminUser, siteRepo, assignRepo, staffRepo);
        Assert.True(adminAllowed.IsSuccess);
    }

    [Fact]
    public async Task SubmitForemanMuster_ShouldCreateHalfAndFullDays_SkipAbsent_AndAttributeSubcontractor()
    {
        var project = new HrmsProject { Id = Guid.NewGuid(), TenantId = _tenantId, Code = "PRJ-M1", Name = "Roadway" };
        var site = new ConstructionSite { Id = Guid.NewGuid(), TenantId = _tenantId, ProjectId = project.Id, Project = project, Code = "ST-M1", Name = "North Gate" };
        var w1 = new StaffMember { Id = Guid.NewGuid(), TenantId = _tenantId, EmployeeCode = "EMP-W1", FullName = "Sub Mason", SubcontractorName = "Delta Masonry" };
        var w2 = new StaffMember { Id = Guid.NewGuid(), TenantId = _tenantId, EmployeeCode = "EMP-W2", FullName = "Direct Helper" };
        var w3 = new StaffMember { Id = Guid.NewGuid(), TenantId = _tenantId, EmployeeCode = "EMP-W3", FullName = "Absent Worker" };

        var dailyRepo = Substitute.For<IDailyWageAttendanceEntryRepository>();
        var projRepo = Substitute.For<IHrmsProjectRepository>();
        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var compRepo = Substitute.For<ICompensationRecordRepository>();

        projRepo.GetByIdAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        siteRepo.GetByIdAsync(site.Id, Arg.Any<CancellationToken>()).Returns(site);
        staffRepo.GetByIdAsync(w1.Id, Arg.Any<CancellationToken>()).Returns(w1);
        staffRepo.GetByIdAsync(w2.Id, Arg.Any<CancellationToken>()).Returns(w2);
        staffRepo.GetByIdAsync(w3.Id, Arg.Any<CancellationToken>()).Returns(w3);
        dailyRepo.ListAsync(null, project.Id, site.Id, Arg.Any<DateOnly?>(), Arg.Any<DateOnly?>(), null, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<DailyWageAttendanceEntry>());
        compRepo.GetRatesForPeriodAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([new CompensationRecord { StaffMemberId = w1.Id, WageBasis = WageBasis.Daily, BaseRate = 500m, Currency = "EGP" }]);

        var added = new List<DailyWageAttendanceEntry>();
        dailyRepo.When(r => r.AddAsync(Arg.Any<DailyWageAttendanceEntry>(), Arg.Any<CancellationToken>()))
            .Do(ci => added.Add(ci.Arg<DailyWageAttendanceEntry>()));

        var handler = new SubmitForemanMusterCommandHandler(dailyRepo, projRepo, siteRepo, assignRepo, staffRepo, compRepo, _uow, _enc, _user);
        var res = await handler.Handle(new SubmitForemanMusterCommand(new SubmitForemanMusterRequest(
            _enc.Encrypt(project.Id),
            _enc.Encrypt(site.Id),
            new DateOnly(2026, 12, 10),
            AutoSubmit: true,
            Rows:
            [
                new(_enc.Encrypt(w1.Id), MusterAttendanceState.Present, OvertimeUnits: 2m),
                new(_enc.Encrypt(w2.Id), MusterAttendanceState.HalfDay, DailyRateOverride: 400m),
                new(_enc.Encrypt(w3.Id), MusterAttendanceState.Absent),
            ]
        )), CancellationToken.None);

        Assert.True(res.IsSuccess);
        Assert.Equal(2, res.Value.CreatedCount);
        Assert.Equal(1, res.Value.AbsentSkippedCount);
        Assert.StartsWith("MUSTER-", res.Value.MusterBatchRef);
        Assert.Contains(added, e => e.StaffMemberId == w1.Id && e.SubcontractorName == "Delta Masonry" && e.Status == DailyWageEntryStatus.Submitted);
        Assert.Contains(added, e => e.StaffMemberId == w2.Id && e.PayableUnits == 0.5m && e.TotalAmount == 200m);
    }

    [Fact]
    public void EgyptianEndOfServiceCalculator_ShouldApplyResignationScalingAndDeductions()
    {
        // Under 2 yrs resignation => 0% gratuity
        var shortRes = EgyptianEndOfServiceCalculator.Calculate(new EndOfServiceCalculationInput(
            new DateOnly(2025, 6, 1), new DateOnly(2026, 12, 1), EndOfServiceReason.Resignation,
            12000m, 5m, 1000m, 500m, 200m, 0m));
        Assert.Equal(0m, shortRes.GratuityAmount);
        Assert.Equal(2000m, shortRes.LeaveEncashmentAmount); // 5 * 400
        Assert.Equal(2300m, shortRes.NetSettlementAmount);   // 0 + 2000 + 1000 - 500 - 200
        Assert.Contains("Advisory calculation", shortRes.LegalDisclaimer);

        // 6 years employer termination => 5 * 0.5 + 1 * 1.0 = 3.5 months * 10000 = 35000
        var termRes = EgyptianEndOfServiceCalculator.Calculate(new EndOfServiceCalculationInput(
            new DateOnly(2020, 12, 1), new DateOnly(2026, 12, 1), EndOfServiceReason.EmployerTermination,
            10000m, 0m, 0m, 0m, 0m, 0m));
        Assert.InRange(termRes.GratuityAmount, 34900m, 35100m);
    }

    [Fact]
    public async Task EndOfServiceApprove_ShouldBlockUnreturnedCustody_ThenApproveAndFinalize()
    {
        var staffId = Guid.NewGuid();
        var settlement = new EndOfServiceSettlement
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SettlementNumber = "EOSB-2026-0001",
            StaffMemberId = staffId,
            Status = EndOfServiceStatus.PendingClearance,
            CustodyCleared = true,
            FinanceCleared = true,
            HrCleared = true,
            SiteManagerCleared = true,
            LegalDisclaimer = EgyptianEndOfServiceCalculator.StandardDisclaimer,
        };

        var repo = Substitute.For<IEndOfServiceSettlementRepository>();
        var custodyRepo = Substitute.For<IEmployeeCustodyRepository>();
        repo.GetByIdAsync(settlement.Id, Arg.Any<CancellationToken>()).Returns(settlement);

        // Unreturned custody blocks approval
        custodyRepo.ListAsync(staffId, null, null, true, Arg.Any<CancellationToken>())
            .Returns([new EmployeeCustody { Id = Guid.NewGuid(), StaffMemberId = staffId, Status = EmployeeCustodyStatus.Issued }]);

        var approveHandler = new ApproveEndOfServiceSettlementCommandHandler(repo, custodyRepo, _uow, _enc, _user);
        var blocked = await approveHandler.Handle(new ApproveEndOfServiceSettlementCommand(_enc.Encrypt(settlement.Id)), CancellationToken.None);
        Assert.True(blocked.IsFailure);
        Assert.Equal("UnreturnedCustody", blocked.Error.Code);

        // Return custody => approval succeeds
        custodyRepo.ListAsync(staffId, null, null, true, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<EmployeeCustody>());
        var approved = await approveHandler.Handle(new ApproveEndOfServiceSettlementCommand(_enc.Encrypt(settlement.Id)), CancellationToken.None);
        Assert.True(approved.IsSuccess);
        Assert.Equal(EndOfServiceStatus.Approved, approved.Value.Status);

        var finalizeHandler = new FinalizeEndOfServiceSettlementCommandHandler(repo, _uow, _enc, _user);
        var finalized = await finalizeHandler.Handle(new FinalizeEndOfServiceSettlementCommand(_enc.Encrypt(settlement.Id)), CancellationToken.None);
        Assert.True(finalized.IsSuccess);
        Assert.Equal(EndOfServiceStatus.Finalized, finalized.Value.Status);
    }

    [Fact]
    public async Task StatutoryExtendedQueries_ShouldProduceNosiForm2AndEtaQuarterlyWithDisclaimers()
    {
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EmployeeCode = "EMP-S1",
            FullName = "Insured Engineer",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            IsSubjectToSocialInsurance = true,
            IsActive = true,
        };
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var personalRepo = Substitute.For<IStaffPersonalRecordRepository>();
        var compRepo = Substitute.For<ICompensationRecordRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();

        staffRepo.GetScopedPagedAsync(1, 1000, null, null, null, "Active", null, null, Arg.Any<CancellationToken>())
            .Returns(([staff], 1));
        personalRepo.GetByStaffMemberIdAsync(staff.Id, Arg.Any<CancellationToken>())
            .Returns(new StaffPersonalRecord { StaffMemberId = staff.Id, NationalId = "29501011234567", SocialInsuranceNumber = "SI-100", TaxId = "TAX-100" });
        compRepo.GetRatesForPeriodAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([new CompensationRecord { StaffMemberId = staff.Id, WageBasis = WageBasis.Monthly, BaseRate = 20000m }]);

        var f2Handler = new GetNosiForm2ReportQueryHandler(staffRepo, personalRepo, compRepo, _user);
        var f2 = await f2Handler.Handle(new GetNosiForm2ReportQuery(2026), CancellationToken.None);
        Assert.True(f2.IsSuccess);
        Assert.Equal(1, f2.Value.TotalInsuredCount);
        Assert.Equal(16700m, f2.Value.TotalInsurableWages); // capped at 2026 max 16,700
        Assert.Contains("NOSI Form 2", f2.Value.FilingDisclaimer);

        var run = new PayrollRun
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Status = PayrollRunStatus.Finalized,
            PayrollPeriod = new PayrollPeriod { StartDate = new DateOnly(2026, 10, 1), EndDate = new DateOnly(2026, 10, 31) },
        };
        runRepo.ListRunsAsync(null, Arg.Any<CancellationToken>()).Returns([run]);
        runRepo.GetEmployeeResultsByRunIdAsync(run.Id, Arg.Any<CancellationToken>())
            .Returns([new PayrollEmployeeResult { StaffMemberId = staff.Id, StaffMember = staff, GrossEarnings = 20000m, IncomeTaxWithholdingAmount = 2500m, MartyrsFundAmount = 10m, NetPayable = 15653m }]);

        var etaHandler = new GetEtaQuarterlyReportQueryHandler(runRepo, personalRepo, _user);
        var eta = await etaHandler.Handle(new GetEtaQuarterlyReportQuery(2026, 4), CancellationToken.None);
        Assert.True(eta.IsSuccess);
        Assert.Equal(1, eta.Value.FinalizedRunsCount);
        Assert.Equal(2500m, eta.Value.TotalTaxWithheld);
        Assert.Contains("ETA Form 4", eta.Value.FilingDisclaimer);
    }

    private sealed class TestHrmsDbContext(DbContextOptions<HrmsDbContext> options, ICurrentUser? user)
        : HrmsDbContext(options, new Core.Infrastructure.Database.DatabaseOptions(), user);

    private HrmsDbContext CreateInMemoryDb()
    {
        var opts = new DbContextOptionsBuilder<HrmsDbContext>()
            .UseInMemoryDatabase($"hrms-scope-closure-{Guid.NewGuid():N}")
            .Options;
        return new TestHrmsDbContext(opts, _user);
    }

    private DataExchangeExecutionContext CreateExchangeContext() =>
        new(
            TenantId: _tenantId,
            ActorUserId: _userId,
            JobId: Guid.NewGuid(),
            Mode: DataExchangeImportMode.Insert,
            MappedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: "Africa/Cairo",
            CancellationToken: CancellationToken.None
        );

    private static DataExchangeRowPayload CreateEmployeeRow(
        int rowNum,
        string code,
        string email,
        string phone,
        string? branchName = null,
        string? projectCode = null
    )
    {
        var values = new Dictionary<string, string?>
        {
            ["EmployeeCode"] = code,
            ["FirstName"] = "Omar",
            ["LastName"] = "Khaled",
            ["Email"] = email,
            ["Phone"] = phone,
            ["JobTitle"] = "Site Engineer",
            ["HireDate"] = "2026-12-01",
            ["WorkerCategory"] = "Regular",
        };
        if (branchName is not null) values["BranchName"] = branchName;
        if (projectCode is not null) values["ProjectCode"] = projectCode;
        return new DataExchangeRowPayload("Employees", rowNum, code, values, new Dictionary<string, Guid>());
    }

    [Fact]
    public async Task StaffImport_ShouldResolveExplicitBranchName()
    {
        await using var db = CreateInMemoryDb();
        var branchId = Guid.NewGuid();
        var branchOps = Substitute.For<IBranchOperationsReader>();
        branchOps.GetActiveByTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns([new BranchOperationsSummary(branchId, _tenantId, "Cairo HQ", "Africa/Cairo")]);

        var provider = new HrmsStaffMemberDataExchangeProvider(db, _enc, null, branchOps);
        var row = CreateEmployeeRow(2, "EMP-BR-1", "emp.br1@example.eg", "01011112221", branchName: "Cairo HQ");

        var res = await provider.ExecuteChunkAsync([row], CreateExchangeContext());
        Assert.Equal(1, res.ConfirmedNewCount);
        var saved = await db.StaffMembers.SingleAsync(s => s.EmployeeCode == "EMP-BR-1");
        Assert.Equal(branchId, saved.HomeBranchId);
    }

    [Fact]
    public async Task StaffImport_ShouldRejectUnknownBranchName()
    {
        await using var db = CreateInMemoryDb();
        var branchOps = Substitute.For<IBranchOperationsReader>();
        branchOps.GetActiveByTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns([new BranchOperationsSummary(Guid.NewGuid(), _tenantId, "Cairo HQ", "Africa/Cairo")]);

        var provider = new HrmsStaffMemberDataExchangeProvider(db, _enc, null, branchOps);
        var row = CreateEmployeeRow(2, "EMP-BR-2", "emp.br2@example.eg", "01011112222", branchName: "Ghost Branch");

        var errors = await provider.ValidateRowAsync(row, CreateExchangeContext());
        Assert.Contains(errors, e => e.ColumnKey == "BranchName" && e.ErrorCode == "INVALID_BRANCH");

        var exec = await provider.ExecuteChunkAsync([row], CreateExchangeContext());
        Assert.Equal(0, exec.ConfirmedNewCount);
        Assert.Empty(db.StaffMembers);
    }

    [Fact]
    public async Task StaffImport_ShouldFallbackToActiveTenantBranchWhenNoBranchOrProjectProvided()
    {
        await using var db = CreateInMemoryDb();
        var fallbackBranchId = Guid.NewGuid();
        var branchOps = Substitute.For<IBranchOperationsReader>();
        branchOps.GetActiveByTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns([new BranchOperationsSummary(fallbackBranchId, _tenantId, "Main Site Branch", "Africa/Cairo")]);

        var provider = new HrmsStaffMemberDataExchangeProvider(db, _enc, null, branchOps);
        var row = CreateEmployeeRow(2, "EMP-BR-3", "emp.br3@example.eg", "01011112223");

        var exec = await provider.ExecuteChunkAsync([row], CreateExchangeContext());
        Assert.Equal(1, exec.ConfirmedNewCount);
        var saved = await db.StaffMembers.SingleAsync(s => s.EmployeeCode == "EMP-BR-3");
        Assert.Equal(fallbackBranchId, saved.HomeBranchId);
    }

    [Fact]
    public async Task StaffImport_ShouldResolveBranchFromProjectCode()
    {
        await using var db = CreateInMemoryDb();
        var projectBranchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();
        db.HrmsProjects.Add(new HrmsProject
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "PRJ-ALX",
            Name = "Alex Tower",
            BranchId = projectBranchId,
        });
        await db.SaveChangesAsync();

        var branchOps = Substitute.For<IBranchOperationsReader>();
        branchOps.GetActiveByTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new BranchOperationsSummary(otherBranchId, _tenantId, "Default Branch", "Africa/Cairo"),
                new BranchOperationsSummary(projectBranchId, _tenantId, "Alex Branch", "Africa/Cairo"),
            ]);

        var provider = new HrmsStaffMemberDataExchangeProvider(db, _enc, null, branchOps);
        var row = CreateEmployeeRow(2, "EMP-BR-4", "emp.br4@example.eg", "01011112224", projectCode: "PRJ-ALX");

        var exec = await provider.ExecuteChunkAsync([row], CreateExchangeContext());
        Assert.Equal(1, exec.ConfirmedNewCount);
        var saved = await db.StaffMembers.SingleAsync(s => s.EmployeeCode == "EMP-BR-4");
        Assert.Equal(projectBranchId, saved.HomeBranchId);
    }
}
