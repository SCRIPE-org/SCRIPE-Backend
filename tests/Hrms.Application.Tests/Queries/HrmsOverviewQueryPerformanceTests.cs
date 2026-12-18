using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Hrms.Application.Abstractions;
using Hrms.Application.Queries.Overview;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.Queries;

public sealed class HrmsOverviewQueryPerformanceTests
{
    private sealed class TestHrmsDbContext(
        DbContextOptions<TestHrmsDbContext> options,
        ICurrentUser? currentUser = null
    ) : HrmsDbContext(options, new DatabaseOptions { Provider = "PostgreSql" }, currentUser);

    [Fact]
    public async Task GetHrmsOverview_AndWorkforceCensus_BatchBranchAndDepartmentReadersOnce()
    {
        var tenantId = Guid.NewGuid();
        var branch1 = Guid.NewGuid();
        var branch2 = Guid.NewGuid();
        var dept1 = Guid.NewGuid();
        var dept2 = Guid.NewGuid();
        var asOfDate = new DateOnly(2026, 6, 15);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermission("hrms-overview.view").Returns(true);
        currentUser.HasPermission("hrms-reports.view").Returns(true);
        currentUser.HasPermission("compensation.view").Returns(true);
        currentUser.HasPermission("branches.scope-override").Returns(true);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var branchReader = Substitute.For<IBranchReader>();
        branchReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, BranchSummary>
                {
                    [branch1] = new BranchSummary(branch1, tenantId, "Cairo HQ", null, true),
                    [branch2] = new BranchSummary(branch2, tenantId, "Alexandria", null, true),
                }
            );

        var deptReader = Substitute.For<IDepartmentReader>();
        deptReader
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, DepartmentSummary>
                {
                    [dept1] = new DepartmentSummary(
                        dept1,
                        tenantId,
                        "Engineering",
                        branch1,
                        true,
                        "ENG",
                        "Engineering",
                        "الهندسة"
                    ),
                    [dept2] = new DepartmentSummary(
                        dept2,
                        tenantId,
                        "Coaching",
                        branch2,
                        true,
                        "COACH",
                        "Coaching",
                        "التدريب"
                    ),
                }
            );

        var overviewRepo = Substitute.For<IHrmsOverviewRepository>();
        overviewRepo
            .GetOverviewDataAsync(asOfDate, null, Arg.Any<CancellationToken>())
            .Returns(
                new HrmsOverviewRawData(
                    new WorkforceOverviewCounts(
                        12,
                        10,
                        1,
                        1,
                        0,
                        new Dictionary<Guid, int> { [branch1] = 7, [branch2] = 5 },
                        new Dictionary<Guid, int> { [dept1] = 8, [dept2] = 4 }
                    ),
                    [],
                    0,
                    0,
                    [],
                    0,
                    new AttendanceOverviewCounts(asOfDate, 10, 8, 1, 0, 0, 1),
                    new CompensationOverviewCounts(10, 0, 0, 0, 150000m, "EGP")
                )
            );

        var overviewHandler = new GetHrmsOverviewQueryHandler(
            overviewRepo,
            idEncryption,
            currentUser,
            deptReader,
            branchReader,
            scopeResolver
        );

        var overviewResult = await overviewHandler.Handle(
            new GetHrmsOverviewQuery(asOfDate),
            CancellationToken.None
        );

        overviewResult.IsSuccess.Should().BeTrue();
        overviewResult
            .Value!.Workforce.BranchDistribution.Select(b => b.Name)
            .Should()
            .BeEquivalentTo(["Cairo HQ", "Alexandria"]);
        overviewResult
            .Value!.Workforce.DepartmentDistribution.Select(d => d.NameAr)
            .Should()
            .BeEquivalentTo(["الهندسة", "التدريب"]);

        await branchReader
            .Received(1)
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await branchReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await deptReader
            .Received(1)
            .GetByIdsAsync(tenantId, Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await deptReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        // Workforce census also batches branch + department lookups cleanly
        var censusRows = new List<WorkforceCensusRow>
        {
            new(
                Guid.NewGuid(),
                "EMP-1",
                "Ali",
                "Samy",
                "Lead",
                null,
                null,
                branch1,
                dept1,
                DateTime.UtcNow.AddYears(-1),
                "Active"
            ),
            new(
                Guid.NewGuid(),
                "EMP-2",
                "Mona",
                "Adel",
                "Coach",
                null,
                null,
                branch2,
                dept2,
                DateTime.UtcNow.AddYears(-1),
                "Active"
            ),
        };
        overviewRepo
            .GetWorkforceCensusAsync(1, 20, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((censusRows, 2));

        branchReader.ClearReceivedCalls();
        deptReader.ClearReceivedCalls();

        var censusHandler = new GetWorkforceCensusReportQueryHandler(
            overviewRepo,
            idEncryption,
            branchReader,
            deptReader,
            currentUser,
            scopeResolver: scopeResolver
        );
        var censusResult = await censusHandler.Handle(
            new GetWorkforceCensusReportQuery(),
            CancellationToken.None
        );

        censusResult.IsSuccess.Should().BeTrue();
        censusResult
            .Value.Items.Select(i => i.HomeBranchName)
            .Should()
            .Equal("Cairo HQ", "Alexandria");
        censusResult
            .Value.Items.Select(i => i.PrimaryDepartmentName)
            .Should()
            .Equal("Engineering", "Coaching");
        await branchReader
            .Received(1)
            .GetByIdsAsync(
                tenantId,
                Arg.Is<IEnumerable<Guid>>(ids =>
                    ids.Count() == 2 && ids.Contains(branch1) && ids.Contains(branch2)
                ),
                Arg.Any<CancellationToken>()
            );
        await branchReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await deptReader
            .Received(1)
            .GetByIdsAsync(
                tenantId,
                Arg.Is<IEnumerable<Guid>>(ids =>
                    ids.Count() == 2 && ids.Contains(dept1) && ids.Contains(dept2)
                ),
                Arg.Any<CancellationToken>()
            );
        await deptReader
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HrmsOverviewRepository_GetOverviewDataAsync_PreservesExactAggregationsWithConsolidatedProjections()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);

        var options = new DbContextOptionsBuilder<TestHrmsDbContext>()
            .UseInMemoryDatabase($"hrms-overview-perf-{Guid.NewGuid():N}")
            .Options;
        await using var db = new TestHrmsDbContext(options, dbUser);

        var staff1 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-001",
            FirstName = "Karim",
            LastName = "Tarek",
            FullName = "Karim Tarek",
            HomeBranchId = branchId,
            IsActive = true,
            HireDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        var staff2 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-002",
            FirstName = "Sara",
            LastName = "Nabil",
            FullName = "Sara Nabil",
            HomeBranchId = branchId,
            IsActive = true,
            HireDate = new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        var endedStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-003",
            FirstName = "Tarek",
            LastName = "Ended",
            FullName = "Tarek Ended",
            HomeBranchId = branchId,
            IsActive = false,
            HireDate = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc),
        };
        db.StaffMembers.AddRange(staff1, staff2, endedStaff);

        var asOf = new DateOnly(2026, 6, 15);
        var workSchedule = new WorkSchedule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Standard Shift",
            Code = "STD-SHIFT",
            Days =
            [
                new WorkScheduleDay
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    DayOfWeek = asOf.DayOfWeek,
                    IsWorkingDay = true,
                },
            ],
        };
        db.WorkSchedules.Add(workSchedule);
        db.StaffScheduleAssignments.Add(
            new StaffScheduleAssignment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = endedStaff.Id,
                WorkScheduleId = workSchedule.Id,
                EffectiveStartDate = new DateOnly(2024, 1, 1),
                EffectiveEndDate = null,
            }
        );
        var leaveTypeId = Guid.NewGuid();
        db.LeaveTypes.Add(
            new LeaveType
            {
                Id = leaveTypeId,
                TenantId = tenantId,
                Code = "ANNUAL",
                NameEn = "Annual Leave",
                NameAr = "إجازة سنوية",
            }
        );

        db.EmploymentContracts.AddRange(
            new EmploymentContract
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff1.Id,
                ContractNumber = "CNT-10",
                Status = EmploymentContractStatus.Active,
                EndDate = asOf.AddDays(10).ToDateTime(TimeOnly.MinValue),
                BaseSalary = 12000m,
            },
            new EmploymentContract
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff2.Id,
                ContractNumber = "CNT-45",
                Status = EmploymentContractStatus.Active,
                EndDate = asOf.AddDays(45).ToDateTime(TimeOnly.MinValue),
            }
        );

        db.LeaveRequests.AddRange(
            new LeaveRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff1.Id,
                LeaveTypeId = leaveTypeId,
                StartDate = asOf.AddDays(3),
                EndDate = asOf.AddDays(5),
                TotalDays = 3m,
                Status = LeaveRequestStatus.Pending,
            },
            new LeaveRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff2.Id,
                LeaveTypeId = leaveTypeId,
                StartDate = asOf,
                EndDate = asOf,
                TotalDays = 1m,
                Status = LeaveRequestStatus.Approved,
            }
        );

        db.CompensationRecords.Add(
            new CompensationRecord
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                StaffMemberId = staff1.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 15000m,
                Currency = "EGP",
                EffectiveFrom = new DateOnly(2025, 1, 1),
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var repo = new HrmsOverviewRepository(db);
        var raw = await repo.GetOverviewDataAsync(asOf, branchId, CancellationToken.None);

        raw.Workforce.TotalHeadcount.Should().Be(3);
        raw.Workforce.ActiveCount.Should().Be(2);
        raw.Workforce.EndedCount.Should().Be(1);
        raw.Attendance.ScheduledCount.Should().Be(2);
        raw.ContractsExpiring30DaysCount.Should().Be(1);
        raw.ContractsExpiring60DaysCount.Should().Be(2);
        raw.ExpiringContracts.Should()
            .ContainSingle(c => c.StaffName == "Karim Tarek" && c.DaysRemaining == 10);
        raw.PendingLeaves.Should()
            .ContainSingle(l => l.StaffName == "Karim Tarek" && l.LeaveTypeName == "Annual Leave");
        raw.Attendance.ApprovedLeaveCount.Should().Be(1);
        raw.UnassignedCompensationCount.Should().Be(1); // staff2 has neither CompRecord nor BaseSalary > 0
        raw.Compensation.MonthlyHeadcount.Should().Be(1);
        raw.Compensation.TotalMonthlyComparableBaseRate.Should().Be(15000m);
    }
}
