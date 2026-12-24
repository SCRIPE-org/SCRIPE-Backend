using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Attendance;
using Hrms.Application.Commands.ProjectCosts;
using Hrms.Application.Commands.Projects;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class ContractingOperationsSlice1Tests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly Dictionary<string, Guid> _idMap = new();

    public ContractingOperationsSlice1Tests()
    {
        _user.TenantId.Returns(_tenantId);
        _user.EffectiveTenantId.Returns(_tenantId);
        _user.Username.Returns("tester");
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
    public void GpsDistanceCalculator_ShouldValidateGeofenceAccurately()
    {
        var site = new ConstructionSite
        {
            Latitude = 30.044420m,
            Longitude = 31.235712m,
            GeofenceRadiusMeters = 200,
            RequireGeofenceCheck = true,
        };

        var inside = GpsDistanceCalculator.EvaluateSiteGeofence(site, 30.044870m, 31.235712m);
        Assert.Equal(GeofenceValidationStatus.InsideGeofence, inside.Status);
        Assert.InRange(inside.DistanceMeters!.Value, 40m, 65m);

        var outside = GpsDistanceCalculator.EvaluateSiteGeofence(site, 30.054420m, 31.235712m);
        Assert.Equal(GeofenceValidationStatus.OutsideGeofence, outside.Status);
        Assert.True(outside.DistanceMeters > 1000m);

        var missing = GpsDistanceCalculator.EvaluateSiteGeofence(site, null, 31.235712m);
        Assert.Equal(GeofenceValidationStatus.LocationUnavailable, missing.Status);

        site.Latitude = null;
        var unconf = GpsDistanceCalculator.EvaluateSiteGeofence(site, 30.044420m, 31.235712m);
        Assert.Equal(GeofenceValidationStatus.SiteUnconfigured, unconf.Status);

        site.Latitude = 30.044420m;
        site.RequireGeofenceCheck = false;
        var disabled = GpsDistanceCalculator.EvaluateSiteGeofence(site, 30.090000m, 31.235712m);
        Assert.Equal(GeofenceValidationStatus.NotApplicable, disabled.Status);
    }

    [Fact]
    public async Task CreateProject_ShouldRejectDuplicateCode()
    {
        var projectRepo = Substitute.For<IHrmsProjectRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        projectRepo
            .GetByCodeAsync(_tenantId, "PRJ-001", Arg.Any<CancellationToken>())
            .Returns(new HrmsProject { Id = Guid.NewGuid(), Code = "PRJ-001", TenantId = _tenantId });

        var handler = new CreateHrmsProjectCommandHandler(
            projectRepo,
            staffRepo,
            _uow,
            _enc,
            _user
        );

        var result = await handler.Handle(
            new CreateHrmsProjectCommand(new CreateHrmsProjectRequest("prj-001", "New Cairo Tower")),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
        Assert.Equal("ProjectCodeExists", result.Error.Code);
    }

    [Fact]
    public async Task AssignStaffToProject_ShouldRejectOverlappingAllocationAbove100Percent()
    {
        var projectId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var projectRepo = Substitute.For<IHrmsProjectRepository>();
        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();

        projectRepo
            .GetByIdAsync(projectId, Arg.Any<CancellationToken>())
            .Returns(new HrmsProject { Id = projectId, TenantId = _tenantId, Status = HrmsProjectStatus.Active });
        staffRepo
            .GetByIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffId, TenantId = _tenantId, FirstName = "Ali", LastName = "Hassan" });
        assignRepo
            .GetOverlappingForStaffAsync(staffId, Arg.Any<DateOnly>(), Arg.Any<DateOnly?>(), null, Arg.Any<CancellationToken>())
            .Returns([new ProjectStaffAssignment { AllocationPercentage = 70m }]);

        var handler = new AssignStaffToProjectCommandHandler(
            assignRepo,
            projectRepo,
            siteRepo,
            staffRepo,
            _uow,
            _enc,
            _user
        );

        var result = await handler.Handle(
            new AssignStaffToProjectCommand(
                new CreateProjectStaffAssignmentRequest(
                    _enc.Encrypt(projectId),
                    null,
                    _enc.Encrypt(staffId),
                    "Site Engineer",
                    40m,
                    new DateOnly(2026, 12, 1)
                )
            ),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
        Assert.Equal("AllocationExceeds100", result.Error.Code);
    }

    [Fact]
    public async Task GenerateProjectLabourCost_ShouldReconcilePennyExactAndTrackUnallocated()
    {
        var runId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var p1 = new HrmsProject { Id = Guid.NewGuid(), Code = "PRJ-A", Name = "Tower A", TenantId = _tenantId };
        var p2 = new HrmsProject { Id = Guid.NewGuid(), Code = "PRJ-B", Name = "Bridge B", TenantId = _tenantId };
        var empSplit = new StaffMember { Id = Guid.NewGuid(), EmployeeCode = "EMP-01", FirstName = "A", LastName = "B", TenantId = _tenantId };
        var empUnalloc = new StaffMember { Id = Guid.NewGuid(), EmployeeCode = "EMP-02", FirstName = "C", LastName = "D", TenantId = _tenantId };

        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = _tenantId,
            Name = "Dec 2026",
            Year = 2026,
            Month = 12,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        var run = new PayrollRun
        {
            Id = runId,
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            PayrollPeriod = period,
            RunNumber = "PR-2026-12-01",
            Status = PayrollRunStatus.Finalized,
        };
        var results = new List<PayrollEmployeeResult>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PayrollRunId = runId,
                StaffMemberId = empSplit.Id,
                StaffMember = empSplit,
                GrossEarnings = 10000m,
                EmployerStatutoryContributions = 1875m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PayrollRunId = runId,
                StaffMemberId = empUnalloc.Id,
                StaffMember = empUnalloc,
                GrossEarnings = 5000m,
                EmployerStatutoryContributions = 937.50m,
            },
        };

        var costRepo = Substitute.For<IProjectLabourCostRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var dailyRepo = Substitute.For<IDailyWageAttendanceEntryRepository>();
        var attRepo = Substitute.For<IAttendanceRecordRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();

        runRepo.GetByIdAsync(runId, Arg.Any<CancellationToken>()).Returns(run);
        runRepo.GetEmployeeResultsByRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns(results);
        costRepo.GetBatchByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns((ProjectLabourCostBatch?)null);
        dailyRepo.GetByPayrollRunIdAsync(runId, Arg.Any<CancellationToken>()).Returns([]);
        attRepo.GetByDateRangeAsync(period.StartDate, period.EndDate, null, null, Arg.Any<CancellationToken>()).Returns([]);
        assignRepo
            .GetActiveInPeriodAsync(Arg.Any<IReadOnlyCollection<Guid>>(), period.StartDate, period.EndDate, Arg.Any<CancellationToken>())
            .Returns([
                new ProjectStaffAssignment { StaffMemberId = empSplit.Id, ProjectId = p1.Id, Project = p1, AllocationPercentage = 33.33m },
                new ProjectStaffAssignment { StaffMemberId = empSplit.Id, ProjectId = p2.Id, Project = p2, AllocationPercentage = 66.67m },
            ]);

        var handler = new GenerateProjectLabourCostAllocationCommandHandler(
            costRepo,
            runRepo,
            dailyRepo,
            attRepo,
            assignRepo,
            _uow,
            _enc,
            _user
        );

        var res = await handler.Handle(
            new GenerateProjectLabourCostAllocationCommand(new GenerateProjectLabourCostRequest(_enc.Encrypt(runId))),
            CancellationToken.None
        );

        Assert.True(res.IsSuccess);
        Assert.Equal(17812.50m, res.Value.Batch.TotalPayrollCost);
        Assert.Equal(11875.00m, res.Value.Batch.TotalAllocatedCost);
        Assert.Equal(5937.50m, res.Value.Batch.TotalUnallocatedCost);
        Assert.Equal(0m, res.Value.Batch.ReconciliationVariance);
        Assert.Equal(17812.50m, res.Value.Lines.Sum(l => l.TotalAllocatedAmount ?? 0m));
    }

    [Fact]
    public async Task GpsCheckIn_ShouldRejectOutsideGeofenceWhenReviewFlagFalse()
    {
        var staffId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var site = new ConstructionSite
        {
            Id = siteId,
            TenantId = _tenantId,
            ProjectId = Guid.NewGuid(),
            Name = "New Capital Site A",
            Latitude = 30.013056m,
            Longitude = 31.208853m,
            GeofenceRadiusMeters = 150,
            RequireGeofenceCheck = true,
            TimeZone = "Africa/Cairo",
        };
        var staff = new StaffMember { Id = staffId, TenantId = _tenantId, FirstName = "Omar", LastName = "Zaki" };

        var attRepo = Substitute.For<IAttendanceRecordRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var siteRepo = Substitute.For<IConstructionSiteRepository>();
        var assignRepo = Substitute.For<IProjectStaffAssignmentRepository>();

        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);

        var handler = new RecordGpsCheckInCommandHandler(
            attRepo,
            staffRepo,
            siteRepo,
            assignRepo,
            _uow,
            _enc,
            _user
        );

        var res = await handler.Handle(
            new RecordGpsCheckInCommand(
                new GpsPunchRequest(
                    _enc.Encrypt(staffId),
                    _enc.Encrypt(siteId),
                    30.050000m,
                    31.208853m,
                    15m,
                    FlagOutsideGeofenceForReview: false
                )
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("OutsideSiteGeofence", res.Error.Code);
    }
}
