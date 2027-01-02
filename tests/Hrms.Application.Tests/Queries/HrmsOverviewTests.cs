using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Overview;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Queries;

public class HrmsOverviewTests
{
    private readonly IHrmsOverviewRepository _overviewRepo =
        Substitute.For<IHrmsOverviewRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchGuid = Guid.NewGuid();
    private readonly string _branchEncryptedId = "enc-branch-99";

    public HrmsOverviewTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.HasPermission("hrms-overview.view").Returns(true);
        _currentUser.HasPermission("hrms-reports.view").Returns(true);
        _currentUser.HasPermission("compensation.view").Returns(true);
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

        _idEncryption.TryDecrypt(_branchEncryptedId).Returns(_branchGuid);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
    }

    [Fact]
    public async Task GetHrmsOverview_WhenAuthorizedWithCompensationPermission_ReturnsFullDashboardWithCompensation()
    {
        var asOfDate = new DateOnly(2026, 6, 1);
        var rawData = new HrmsOverviewRawData(
            new WorkforceOverviewCounts(
                100,
                85,
                5,
                2,
                8,
                new Dictionary<Guid, int> { { _branchGuid, 50 } },
                new Dictionary<Guid, int> { { Guid.NewGuid(), 30 } }
            ),
            new List<ExpiringContractSummary>
            {
                new(
                    Guid.NewGuid(),
                    "Ahmed Farouk",
                    Guid.NewGuid(),
                    "CNT-2026-001",
                    "FixedTerm",
                    new DateOnly(2026, 6, 25),
                    24
                ),
            },
            1,
            3,
            new List<PendingLeaveSummary>
            {
                new(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Sarah Nabil",
                    "Annual",
                    new DateOnly(2026, 6, 10),
                    new DateOnly(2026, 6, 15),
                    5
                ),
            },
            4,
            new AttendanceOverviewCounts(asOfDate, 85, 78, 5, 2, 1, 4),
            new CompensationOverviewCounts(70, 10, 5, 0, 1750000m, "EGP")
        );

        _overviewRepo
            .GetOverviewDataAsync(asOfDate, null, Arg.Any<CancellationToken>())
            .Returns(rawData);

        var handler = new GetHrmsOverviewQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetHrmsOverviewQuery(asOfDate),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();

        var wf = result.Value!.Workforce;
        wf.TotalHeadcount.Should().Be(100);
        wf.ActiveCount.Should().Be(85);
        wf.ProbationCount.Should().Be(5);
        wf.PendingStartCount.Should().Be(2);
        wf.EndedCount.Should().Be(8);
        wf.BranchDistribution.Should().HaveCount(1);
        wf.DepartmentDistribution.Should().HaveCount(1);

        var att = result.Value.Attention;
        att.ContractsExpiring30DaysCount.Should().Be(1);
        att.ContractsExpiring60DaysCount.Should().Be(3);
        att.ExpiringContracts.Should().HaveCount(1);
        att.PendingLeaveRequests.Should().HaveCount(1);
        att.UnassignedCompensationCount.Should().Be(4);

        var atten = result.Value.Attendance;
        atten.PresentCount.Should().Be(78);
        atten.LateCount.Should().Be(5);
        atten.ConfirmedAbsentCount.Should().Be(1);
        atten.ApprovedLeaveCount.Should().Be(4);

        var comp = result.Value.Compensation;
        comp.IsRestricted.Should().BeFalse();
        comp.MonthlyHeadcount.Should().Be(70);
        comp.DailyHeadcount.Should().Be(10);
        comp.HourlyHeadcount.Should().Be(5);
        comp.TotalMonthlyComparableBaseRate.Should().Be(1750000m);
        comp.Currency.Should().Be("EGP");
    }

    [Fact]
    public async Task GetHrmsOverview_WhenCallerLacksCompensationPermission_RedactsCompensationDetails()
    {
        _currentUser.HasPermission("compensation.view").Returns(false);

        var asOfDate = new DateOnly(2026, 6, 1);
        var rawData = new HrmsOverviewRawData(
            new WorkforceOverviewCounts(50, 45, 2, 1, 2, new(), new()),
            new List<ExpiringContractSummary>(),
            0,
            0,
            new List<PendingLeaveSummary>(),
            0,
            new AttendanceOverviewCounts(asOfDate, 45, 40, 2, 1, 0, 2),
            new CompensationOverviewCounts(40, 5, 0, 0, 1000000m, "EGP")
        );

        _overviewRepo
            .GetOverviewDataAsync(asOfDate, null, Arg.Any<CancellationToken>())
            .Returns(rawData);

        var handler = new GetHrmsOverviewQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetHrmsOverviewQuery(asOfDate),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var comp = result.Value!.Compensation;
        comp.IsRestricted.Should().BeTrue();
        comp.MonthlyHeadcount.Should().BeNull();
        comp.DailyHeadcount.Should().BeNull();
        comp.HourlyHeadcount.Should().BeNull();
        comp.TotalMonthlyComparableBaseRate.Should().BeNull();
    }

    [Fact]
    public async Task GetHrmsOverview_WithBranchFilter_PassesDecryptedBranchGuid()
    {
        var asOfDate = new DateOnly(2026, 6, 1);
        var rawData = new HrmsOverviewRawData(
            new WorkforceOverviewCounts(30, 28, 1, 0, 1, new(), new()),
            new List<ExpiringContractSummary>(),
            0,
            0,
            new List<PendingLeaveSummary>(),
            0,
            new AttendanceOverviewCounts(asOfDate, 28, 25, 1, 0, 0, 2),
            new CompensationOverviewCounts(28, 0, 0, 0, 500000m, "EGP")
        );

        _overviewRepo
            .GetOverviewDataAsync(asOfDate, _branchGuid, Arg.Any<CancellationToken>())
            .Returns(rawData);

        var handler = new GetHrmsOverviewQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetHrmsOverviewQuery(asOfDate, _branchEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _overviewRepo
            .Received(1)
            .GetOverviewDataAsync(asOfDate, _branchGuid, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetWorkforceCensusReport_ReturnsPagedResultsWithEncryptedIds()
    {
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();

        var rows = new List<WorkforceCensusRow>
        {
            new(
                staffId,
                "EMP-000010",
                "Hossam",
                "Hassan",
                "Software Architect",
                Guid.NewGuid(),
                "Principal",
                branchId,
                deptId,
                new DateTime(2024, 1, 15),
                "Active"
            ),
        };

        _overviewRepo
            .GetWorkforceCensusAsync(1, 20, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((rows, 1));

        var handler = new GetWorkforceCensusReportQueryHandler(
            _overviewRepo,
            _idEncryption,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetWorkforceCensusReportQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.TotalCount.Should().Be(1);
        result.Value.Items.Should().HaveCount(1);

        var item = result.Value.Items[0];
        item.StaffMemberId.Should().Be($"enc-{staffId}");
        item.EmployeeCode.Should().Be("EMP-000010");
        item.FullName.Should().Be("Hossam Hassan");
        item.JobTitle.Should().Be("Software Architect");
        item.JobGradeName.Should().Be("Principal");
        item.BranchId.Should().Be($"enc-{branchId}");
        item.PrimaryDepartmentId.Should().Be($"enc-{deptId}");
        item.Status.Should().Be("Active");
    }

    [Fact]
    public async Task GetExpiringContractsReport_ReturnsPagedContractsWithinWindow()
    {
        var contractId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var rows = new List<ExpiringContractRow>
        {
            new(
                contractId,
                "CNT-2026-099",
                staffId,
                "Youssef",
                "El-Sharif",
                _branchGuid,
                "FixedTerm",
                new DateTime(2025, 7, 1),
                new DateTime(2026, 7, 1),
                30,
                "Active"
            ),
        };

        _overviewRepo
            .GetExpiringContractsAsync(1, 20, 60, null, Arg.Any<CancellationToken>())
            .Returns((rows, 1));

        var handler = new GetExpiringContractsReportQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            _scopeResolver
        );
        var result = await handler.Handle(
            new GetExpiringContractsReportQuery(1, 20, 60),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.TotalCount.Should().Be(1);
        result.Value.Items.Should().HaveCount(1);

        var item = result.Value.Items[0];
        item.ContractId.Should().Be($"enc-{contractId}");
        item.ContractNumber.Should().Be("CNT-2026-099");
        item.StaffName.Should().Be("Youssef El-Sharif");
        item.DaysRemaining.Should().Be(30);
    }

    [Fact]
    public async Task GetWorkforceCensusReport_ShouldPopulateBranchAndDepartmentNames_WhenReadersProvided()
    {
        var staffId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();

        var rows = new List<WorkforceCensusRow>
        {
            new(
                staffId,
                "EMP-000011",
                "Nour",
                "Adel",
                "Product Manager",
                null,
                null,
                branchId,
                deptId,
                new DateTime(2024, 3, 1),
                "Active"
            ),
        };

        _overviewRepo
            .GetWorkforceCensusAsync(1, 20, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((rows, 1));
        var branchSummary = new BranchSummary(branchId, _tenantId, "Alexandria Hub", "ALX", true);
        branchReader
            .GetByIdAsync(_tenantId, branchId, Arg.Any<CancellationToken>())
            .Returns(branchSummary);
        branchReader
            .GetByIdsAsync(_tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, BranchSummary> { [branchId] = branchSummary });
        var deptSummary = new DepartmentSummary(
            deptId,
            _tenantId,
            "Product",
            branchId,
            true,
            "PRD",
            "Product",
            "المنتج"
        );
        deptReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(deptSummary);
        deptReader
            .GetByIdsAsync(_tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DepartmentSummary> { [deptId] = deptSummary });

        var handler = new GetWorkforceCensusReportQueryHandler(
            _overviewRepo,
            _idEncryption,
            branchReader,
            deptReader,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetWorkforceCensusReportQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var item = result.Value!.Items[0];
        item.HomeBranchName.Should().Be("Alexandria Hub");
        item.PrimaryDepartmentName.Should().Be("Product");
    }

    [Fact]
    public async Task GetHrmsOverview_WhenDepartmentReaderProvided_PopulatesLocalizedDepartmentNames()
    {
        var asOfDate = new DateOnly(2026, 6, 1);
        var deptId = Guid.NewGuid();
        var branchReader = Substitute.For<IBranchReader>();
        var deptReader = Substitute.For<IDepartmentReader>();

        var rawData = new HrmsOverviewRawData(
            new WorkforceOverviewCounts(
                10,
                10,
                0,
                0,
                0,
                new Dictionary<Guid, int> { { _branchGuid, 10 } },
                new Dictionary<Guid, int> { { deptId, 10 } }
            ),
            new List<ExpiringContractSummary>(),
            0,
            0,
            new List<PendingLeaveSummary>(),
            0,
            new AttendanceOverviewCounts(asOfDate, 10, 10, 0, 0, 0, 0),
            new CompensationOverviewCounts(10, 0, 0, 0, 100000m, "EGP")
        );

        _overviewRepo
            .GetOverviewDataAsync(asOfDate, null, Arg.Any<CancellationToken>())
            .Returns(rawData);
        var hqBranchSummary = new BranchSummary(_branchGuid, _tenantId, "Cairo HQ", "CHQ", true);
        branchReader
            .GetByIdAsync(_tenantId, _branchGuid, Arg.Any<CancellationToken>())
            .Returns(hqBranchSummary);
        branchReader
            .GetByIdsAsync(_tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, BranchSummary> { [_branchGuid] = hqBranchSummary });
        var finDeptSummary = new DepartmentSummary(
            deptId,
            _tenantId,
            "Finance",
            _branchGuid,
            true,
            "FIN",
            "Finance",
            "المالية"
        );
        deptReader
            .GetByIdAsync(_tenantId, deptId, Arg.Any<CancellationToken>())
            .Returns(finDeptSummary);
        deptReader
            .GetByIdsAsync(_tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DepartmentSummary> { [deptId] = finDeptSummary });

        var handler = new GetHrmsOverviewQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            deptReader,
            branchReader,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetHrmsOverviewQuery(asOfDate),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var deptItem = result.Value!.Workforce.DepartmentDistribution[0];
        deptItem.Name.Should().Be("Finance");
        deptItem.NameAr.Should().Be("المالية");
        deptItem.Count.Should().Be(10);
    }

    [Fact]
    public async Task GetHrmsOverview_ForwardsPendingLeaveTypeLocalizationAndPreservesUserDefinedNullArabic()
    {
        var asOfDate = new DateOnly(2026, 6, 1);
        var rawData = new HrmsOverviewRawData(
            new WorkforceOverviewCounts(10, 10, 0, 0, 0, new(), new()),
            new List<ExpiringContractSummary>(),
            0,
            0,
            new List<PendingLeaveSummary>
            {
                new(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Mona Ali",
                    "Annual Leave",
                    new DateOnly(2026, 6, 10),
                    new DateOnly(2026, 6, 12),
                    3m,
                    "إجازة اعتيادية سنوية",
                    "ANNUAL"
                ),
                new(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Karim Omar",
                    "Founder Sabbatical",
                    new DateOnly(2026, 6, 15),
                    new DateOnly(2026, 6, 15),
                    1m,
                    null,
                    "CUSTOM_SABBATICAL"
                ),
            },
            0,
            new AttendanceOverviewCounts(asOfDate, 10, 10, 0, 0, 0, 0),
            new CompensationOverviewCounts(10, 0, 0, 0, 100000m, "EGP"),
            PendingLeaveRequestsTotalCount: 2
        );

        _overviewRepo
            .GetOverviewDataAsync(asOfDate, null, Arg.Any<CancellationToken>())
            .Returns(rawData);

        var handler = new GetHrmsOverviewQueryHandler(
            _overviewRepo,
            _idEncryption,
            _currentUser,
            scopeResolver: _scopeResolver
        );
        var result = await handler.Handle(
            new GetHrmsOverviewQuery(asOfDate),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var pending = result.Value!.Attention.PendingLeaveRequests;
        pending.Should().HaveCount(2);

        pending[0].LeaveTypeName.Should().Be("Annual Leave");
        pending[0].LeaveTypeNameAr.Should().Be("إجازة اعتيادية سنوية");
        pending[0].LeaveTypeCode.Should().Be("ANNUAL");

        pending[1].LeaveTypeName.Should().Be("Founder Sabbatical");
        pending[1].LeaveTypeNameAr.Should().BeNull();
        pending[1].LeaveTypeCode.Should().Be("CUSTOM_SABBATICAL");
    }
}
