using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.Commands.Payroll;
using Microsoft.Extensions.Logging;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests;

public sealed class UatRemediationRegressionTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BranchId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ICurrentUser CreateTenantAdmin()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(TenantId);
        user.EffectiveTenantId.Returns(TenantId);
        user.IsSuperAdmin.Returns(true);
        user.IsSystemProtectedAdmin.Returns(true);
        user.IsPersonalAccessToken.Returns(false);
        user.CanAccessTenant(TenantId).Returns(true);
        return user;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    private static ISecureIdCodec CreatePassthroughCodec()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        return codec;
    }

    // ── C1: WorkSchedule list mapping includes grace periods & days, update preserves Sun–Thu in-place ──

    [Fact]
    public void WorkSchedule_ToListResponse_IncludesGracePeriodsAndDays()
    {
        var ids = new SecureIdMapper(CreatePassthroughCodec());
        var schedule = new WorkSchedule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Code = "T-WS-OFFICE",
            Name = "Head Office Sun-Thu",
            IsActive = true,
            WeeklyHours = 40m,
            GraceLateMinutes = 15,
            GraceEarlyDepartureMinutes = 10,
            Days = Enumerable
                .Range(0, 7)
                .Select(d => new WorkScheduleDay
                {
                    DayOfWeek = (DayOfWeek)d,
                    IsWorkingDay = d <= 4,
                    StartTime = d <= 4 ? TimeSpan.FromHours(9) : null,
                    EndTime = d <= 4 ? TimeSpan.FromHours(17) : null,
                    BreakMinutes = 0,
                    ExpectedHours = d <= 4 ? 8m : 0m,
                })
                .ToList(),
        };

        var dto = schedule.ToListResponse(ids);

        Assert.Equal(15, dto.GraceLateMinutes);
        Assert.Equal(10, dto.GraceEarlyDepartureMinutes);
        Assert.Equal(5, dto.WorkingDaysCount);
        Assert.NotNull(dto.Days);
        Assert.Equal(7, dto.Days!.Count);
        Assert.Equal(5, dto.Days.Count(d => d.IsWorkingDay));
    }

    [Fact]
    public async Task UpdateWorkSchedule_PreservesSunThuAndGraceInPlace()
    {
        var scheduleId = Guid.NewGuid();
        var sunDayId = Guid.NewGuid();
        var existing = new WorkSchedule
        {
            Id = scheduleId,
            TenantId = TenantId,
            Code = "T-WS-OFFICE",
            Name = "Old Name",
            IsActive = true,
            GraceLateMinutes = 0,
            GraceEarlyDepartureMinutes = 0,
            Days =
            [
                new WorkScheduleDay
                {
                    Id = sunDayId,
                    TenantId = TenantId,
                    WorkScheduleId = scheduleId,
                    DayOfWeek = DayOfWeek.Sunday,
                    IsWorkingDay = false,
                },
            ],
        };

        var repo = Substitute.For<IWorkScheduleRepository>();
        repo.GetByIdWithDaysAsync(scheduleId, Arg.Any<CancellationToken>()).Returns(existing);
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var enc = CreatePassthroughEncryption();
        var user = CreateTenantAdmin();
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new UpdateWorkScheduleCommandHandler(repo, enc, uow, user, scope);
        var cmd = new UpdateWorkScheduleCommand(
            Id: scheduleId.ToString(),
            Name: "Head Office Sun-Thu",
            Description: "Updated",
            IsActive: true,
            GraceLateMinutes: 15,
            GraceEarlyDepartureMinutes: 5,
            Days: Enumerable
                .Range(0, 7)
                .Select(d => new WorkScheduleDayDto(
                    DayOfWeek: d,
                    IsWorkingDay: d <= 4,
                    StartTime: d <= 4 ? "09:00" : null,
                    EndTime: d <= 4 ? "17:00" : null,
                    BreakMinutes: 0,
                    ExpectedHours: d <= 4 ? 8m : 0m
                ))
                .ToList()
        );

        var result = await handler.Handle(cmd, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15, existing.GraceLateMinutes);
        Assert.Equal(5, existing.GraceEarlyDepartureMinutes);
        Assert.Equal(40m, existing.WeeklyHours);
        Assert.Equal(5, existing.Days.Count(d => d.IsWorkingDay));
        // Updated Sunday in-place (kept original row ID) instead of Clear/re-add
        Assert.Contains(existing.Days, d => d.Id == sunDayId && d.IsWorkingDay);
    }

    // ── C4: Contract -> Compensation Sync, Zero Double Counting, and 0-Salary SI Fix ──

    [Fact]
    public async Task ContractCompensationSync_CreatesEffectiveDatedRecordAndClosesPrior()
    {
        var staffId = Guid.NewGuid();
        var priorRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            StaffMemberId = staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 30_000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            EffectiveTo = null,
        };
        var stored = new List<CompensationRecord> { priorRecord };

        var compRepo = Substitute.For<ICompensationRecordRepository>();
        compRepo.GetByStaffMemberIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(stored);
        compRepo
            .When(r => r.AddAsync(Arg.Any<CompensationRecord>(), Arg.Any<CancellationToken>()))
            .Do(ci => stored.Add(ci.Arg<CompensationRecord>()));

        var contract = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            StaffMemberId = staffId,
            ContractNumber = "CNT-2026-001",
            StartDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            BaseSalary = 45_000m,
            Currency = "EGP",
            Status = EmploymentContractStatus.Active,
            IsActive = true,
        };

        await ContractCompensationSyncHelper.SyncFromActiveContractAsync(
            compRepo,
            contract,
            "Contract created",
            CancellationToken.None
        );

        Assert.Equal(2, stored.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), priorRecord.EffectiveTo);
        var synced = stored.Single(r => r.SourceContractId == contract.Id);
        Assert.Equal(45_000m, synced.BaseRate);
        Assert.Equal(new DateOnly(2026, 12, 1), synced.EffectiveFrom);

        // Idempotent second call must not duplicate
        await ContractCompensationSyncHelper.SyncFromActiveContractAsync(
            compRepo,
            contract,
            "Contract created",
            CancellationToken.None
        );
        Assert.Equal(2, stored.Count);
    }

    [Fact]
    public async Task MergeContractFallbacks_DoesNotDoubleCountWhenCompRecordExists()
    {
        var staffWithComp = new StaffMember { Id = Guid.NewGuid(), TenantId = TenantId };
        var staffMissingComp = new StaffMember { Id = Guid.NewGuid(), TenantId = TenantId };

        var existingComp = new List<CompensationRecord>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                StaffMemberId = staffWithComp.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 45_000m,
                EffectiveFrom = new DateOnly(2026, 12, 1),
            },
        };

        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        contractRepo
            .GetByStaffMemberIdAsync(staffMissingComp.Id, Arg.Any<CancellationToken>())
            .Returns([
                new EmploymentContract
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    StaffMemberId = staffMissingComp.Id,
                    ContractNumber = "CNT-LEG-01",
                    StartDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
                    BaseSalary = 20_000m,
                    Currency = "EGP",
                    Status = EmploymentContractStatus.Active,
                    IsActive = true,
                },
            ]);

        var merged = await ContractCompensationSyncHelper.MergeContractFallbacksAsync(
            contractRepo,
            [staffWithComp, staffMissingComp],
            existingComp,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 31),
            CancellationToken.None
        );

        Assert.Single(merged, r => r.StaffMemberId == staffWithComp.Id);
        Assert.Single(merged, r => r.StaffMemberId == staffMissingComp.Id && r.BaseRate == 20_000m);
        await contractRepo.DidNotReceive().GetByStaffMemberIdAsync(staffWithComp.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void EgyptianStatutoryCalculator_ZeroBaseSalary_ChargesZeroSocialInsuranceAndFlagsReview()
    {
        var calc = new EgyptianStatutoryCalculator();
        var result = calc.Calculate(
            grossEarnings: 0m,
            baseSalary: 0m,
            isSubjectToInsurance: true,
            periodStartDate: new DateOnly(2026, 12, 1),
            periodEndDate: new DateOnly(2026, 12, 31),
            components: [],
            nationalId: "29001010101234",
            wageBasis: WageBasis.Monthly
        );

        Assert.Equal(0m, result.InsurableWage);
        Assert.Equal(0m, result.EmployeeSocialInsurance);
        Assert.Equal(0m, result.EmployerSocialInsurance);
        Assert.True(result.RequiresReview);
        Assert.Contains(result.StatutoryLines, l => l.IsPendingReview && l.Amount == 0m);
    }

    // ── H2: Duplicate Email / Normalized Phone Rejected ──

    [Fact]
    public async Task StaffMemberCreationService_RejectsDuplicateEmailAndPhone()
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetNextEmployeeCodeAsync(TenantId, Arg.Any<CancellationToken>()).Returns("EMP-000002");
        repo.ExistsByEmailAsync(TenantId, "dup@company.com", null, Arg.Any<CancellationToken>())
            .Returns(true);
        repo.ExistsByPhoneAsync(TenantId, "+201098765432", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var features = Substitute.For<IFeatureChecker>();
        features.GetLimitAsync(TenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>()).Returns(-1);

        var svc = new StaffMemberCreationService(
            repo,
            CreatePassthroughEncryption(),
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            Substitute.For<ILocalizer>(),
            features
        );

        var dupEmail = await svc.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: TenantId,
                FullName: "Test Dup Email",
                Email: "dup@company.com",
                Phone: null
            )
        );
        Assert.True(dupEmail.IsFailure);
        Assert.Contains("email", dupEmail.Error.Message, StringComparison.OrdinalIgnoreCase);

        var dupPhone = await svc.CreateAsync(
            new StaffMemberCreationInput(
                TenantId: TenantId,
                FullName: "Test Dup Phone",
                Email: "unique@company.com",
                Phone: "01098765432"
            )
        );
        Assert.True(dupPhone.IsFailure);
        Assert.Contains("phone", dupPhone.Error.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ── H4: Termination Date Before Hire / Contract Start Rejected ──

    [Fact]
    public async Task TerminateEmployment_BeforeHireDate_ReturnsValidationError()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            HireDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
        };
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.CanAccessBranchAsync(TenantId, BranchId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new TerminateEmploymentCommandHandler(
            repo,
            Substitute.For<IEmploymentLifecycleChangeRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            CreateTenantAdmin(),
            scope
        );

        var res = await handler.Handle(
            new TerminateEmploymentCommand(
                staffId.ToString(),
                new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                "Resignation",
                null
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("InvalidTerminationDate", res.Error.Code);
    }

    [Fact]
    public async Task TerminateContract_BeforeStartDate_ReturnsValidationError()
    {
        var staffId = Guid.NewGuid();
        var contractId = Guid.NewGuid();
        var contract = new EmploymentContract
        {
            Id = contractId,
            TenantId = TenantId,
            StaffMemberId = staffId,
            ContractNumber = "CNT-1",
            StartDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            Status = EmploymentContractStatus.Active,
            IsActive = true,
        };
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            HireDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
        };
        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        contractRepo.GetByIdAsync(contractId, Arg.Any<CancellationToken>()).Returns(contract);
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.CanAccessBranchAsync(TenantId, BranchId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new TerminateEmploymentContractCommandHandler(
            contractRepo,
            Substitute.For<IEmploymentLifecycleChangeRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            CreateTenantAdmin(),
            staffRepo,
            scope
        );

        var res = await handler.Handle(
            new TerminateEmploymentContractCommand(
                contractId.ToString(),
                new TerminateEmploymentContractRequest(
                    new DateTime(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc),
                    "Early test"
                )
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("InvalidTerminationDate", res.Error.Code);
    }

    // ── M4: Employment Record Blocked for Inactive/Terminated Staff ──

    [Fact]
    public async Task CreateEmploymentRecord_ForTerminatedStaff_ReturnsValidationError()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            IsActive = false,
        };
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.CanAccessBranchAsync(TenantId, BranchId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new CreateEmploymentRecordCommandHandler(
            Substitute.For<IEmploymentRecordRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IStaffReader>(),
            Substitute.For<ILocalizer>(),
            CreateTenantAdmin(),
            staffRepo,
            scope
        );

        var res = await handler.Handle(
            new CreateEmploymentRecordCommand(
                staffId.ToString(),
                "FullTime",
                new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
                null
            ),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Contains("inactive", res.Error.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ── M6: AttendancePolicyCalculator Uses Record Timezone (Africa/Cairo) ──

    [Fact]
    public void AttendancePolicyCalculator_AfricaCairo_EvaluatesLocalWallClock()
    {
        // December in Cairo is UTC+2: 07:00 UTC == 09:00 Africa/Cairo local time (on time for 09:00 schedule!)
        var record = new AttendanceRecord
        {
            Date = new DateOnly(2026, 12, 1),
            CheckInTime = new DateTimeOffset(2026, 12, 1, 7, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero),
            Timezone = "Africa/Cairo",
        };
        var shift = new ShiftTemplate
        {
            StartTime = TimeSpan.FromHours(9),
            EndTime = TimeSpan.FromHours(17),
            DurationHours = 8m,
            GraceLateMinutes = 15,
            GraceEarlyDepartureMinutes = 15,
        };

        AttendancePolicyCalculator.ApplyPolicy(record, shift);

        Assert.Equal(0, record.LateMinutes);
        Assert.Equal(0, record.EarlyDepartureMinutes);
        Assert.Equal(8m, record.TotalWorkedHours);
    }

    // ── L4: Delete Staff Member Blocked When Operational History Exists ──

    [Fact]
    public async Task DeleteStaffMember_WithOperationalHistory_ReturnsConflictError()
    {
        var staffId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = staffId,
            TenantId = TenantId,
            HomeBranchId = BranchId,
            IsActive = true,
        };
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(staff);
        repo.FindDeletionBlockerReasonAsync(staffId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("Cannot delete employee because linked employment contracts, payroll results exist. Terminate or deactivate the employee instead to preserve history.");
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.CanAccessBranchAsync(TenantId, BranchId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new DeleteStaffMemberCommandHandler(
            repo,
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            CreateTenantAdmin(),
            scope
        );

        var res = await handler.Handle(new DeleteStaffMemberCommand(staffId.ToString()), CancellationToken.None);

        Assert.True(res.IsFailure);
        Assert.Equal("EmployeeHasOperationalHistory", res.Error.Code);
        repo.DidNotReceive().Delete(Arg.Any<StaffMember>());
    }

    // ── L5: Payroll Duplicate Draft (NeedsReview) & Finalized Run Protection ──

    [Fact]
    public async Task GenerateDraftPayrollRun_WhenNeedsReviewDraftExists_ReturnsDraftExistsConflict()
    {
        var periodId = Guid.NewGuid();
        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = TenantId,
            Year = 2026,
            Month = 12,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = PayrollPeriodStatus.Open,
        };
        var periodRepo = Substitute.For<IPayrollPeriodRepository>();
        periodRepo.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(period);

        var runRepo = Substitute.For<IPayrollRunRepository>();
        runRepo.GetLatestDraftByPeriodIdAsync(periodId, Arg.Any<CancellationToken>())
            .Returns(new PayrollRun
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PayrollPeriodId = periodId,
                Status = PayrollRunStatus.NeedsReview,
            });

        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GenerateDraftPayrollRunCommandHandler(
            periodRepo,
            runRepo,
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<ICompensationComponentRepository>(),
            Substitute.For<IAttendanceRecordRepository>(),
            Substitute.For<IGrossEarningsCalculator>(),
            Substitute.For<IEgyptianStatutoryCalculator>(),
            Substitute.For<IStaffPersonalRecordRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILogger<GenerateDraftPayrollRunCommandHandler>>(),
            CreateTenantAdmin(),
            scope
        );

        var res = await handler.Handle(
            new GenerateDraftPayrollRunCommand(new GenerateDraftPayrollRunRequest(periodId.ToString())),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("DraftExists", res.Error.Code);
    }

    [Fact]
    public async Task GenerateDraftPayrollRun_WhenFinalizedRunExists_ReturnsFinalizedRunExistsConflict()
    {
        var periodId = Guid.NewGuid();
        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = TenantId,
            Year = 2026,
            Month = 12,
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = PayrollPeriodStatus.Open,
        };
        var periodRepo = Substitute.For<IPayrollPeriodRepository>();
        periodRepo.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(period);

        var runRepo = Substitute.For<IPayrollRunRepository>();
        runRepo.GetLatestDraftByPeriodIdAsync(periodId, Arg.Any<CancellationToken>())
            .Returns((PayrollRun?)null);
        runRepo.ListRunsAsync(periodId, Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new PayrollRun
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    PayrollPeriodId = periodId,
                    Status = PayrollRunStatus.Finalized,
                },
            });

        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(TenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GenerateDraftPayrollRunCommandHandler(
            periodRepo,
            runRepo,
            Substitute.For<IStaffMemberRepository>(),
            Substitute.For<ICompensationRecordRepository>(),
            Substitute.For<ICompensationComponentRepository>(),
            Substitute.For<IAttendanceRecordRepository>(),
            Substitute.For<IGrossEarningsCalculator>(),
            Substitute.For<IEgyptianStatutoryCalculator>(),
            Substitute.For<IStaffPersonalRecordRepository>(),
            CreatePassthroughEncryption(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<ILogger<GenerateDraftPayrollRunCommandHandler>>(),
            CreateTenantAdmin(),
            scope
        );

        var res = await handler.Handle(
            new GenerateDraftPayrollRunCommand(new GenerateDraftPayrollRunRequest(periodId.ToString())),
            CancellationToken.None
        );

        Assert.True(res.IsFailure);
        Assert.Equal("FinalizedRunExists", res.Error.Code);
    }
}
