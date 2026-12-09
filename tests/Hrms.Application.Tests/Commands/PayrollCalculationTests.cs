using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Payroll;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class PayrollCalculationTests
{
    private readonly IPayrollPeriodRepository _periodRepository =
        Substitute.For<IPayrollPeriodRepository>();
    private readonly IPayrollRunRepository _runRepository = Substitute.For<IPayrollRunRepository>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly ICompensationRecordRepository _compensationRepository =
        Substitute.For<ICompensationRecordRepository>();
    private readonly ICompensationComponentRepository _componentRepository =
        Substitute.For<ICompensationComponentRepository>();
    private readonly IAttendanceRecordRepository _attendanceRepository =
        Substitute.For<IAttendanceRecordRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILogger<CreatePayrollPeriodCommandHandler> _periodLogger = Substitute.For<
        ILogger<CreatePayrollPeriodCommandHandler>
    >();
    private readonly ILogger<GenerateDraftPayrollRunCommandHandler> _generateLogger =
        Substitute.For<ILogger<GenerateDraftPayrollRunCommandHandler>>();
    private readonly ILogger<RecalculateDraftPayrollRunCommandHandler> _recalcLogger =
        Substitute.For<ILogger<RecalculateDraftPayrollRunCommandHandler>>();

    private readonly GrossEarningsCalculator _calculator = new();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _periodId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();

    public PayrollCalculationTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.HasPermission("payroll.view").Returns(true);
        _currentUser.HasPermission("payroll.calculate").Returns(true);
        _currentUser.HasPermission("payroll.view-sensitive").Returns(true);

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var str = ci.Arg<string>();
                if (str == $"enc-{_periodId}")
                    return _periodId;
                if (str == $"enc-{_runId}")
                    return _runId;
                if (str == $"enc-{_staffId}")
                    return _staffId;
                return null;
            });
    }

    [Fact]
    public void GrossEarningsCalculator_MonthlyFullPeriod_ShouldReturnFullBaseSalary()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Ahmed",
            LastName = "Ali",
            HireDate = new DateTime(2025, 1, 1),
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 12000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        var result = _calculator.Calculate(
            staff,
            new[] { comp },
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        result.EmployeeResult.BaseEarnings.Should().Be(12000m);
        result.EmployeeResult.GrossEarnings.Should().Be(12000m);
        result.EmployeeResult.RequiresReview.Should().BeFalse();
        result
            .LineItems.Should()
            .ContainSingle(l => l.LineType == PayrollLineType.BaseWage && l.Amount == 12000m);
    }

    [Fact]
    public void GrossEarningsCalculator_MonthlyMidPeriodJoiner_ShouldProrateByCalendarDays()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Youssef",
            LastName = "Hassan",
            HireDate = new DateTime(2026, 10, 16), // Joined mid-month in a 31-day month
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 31000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 10, 16),
        };

        var result = _calculator.Calculate(
            staff,
            new[] { comp },
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        // 31 days total, active from 16 to 31 = 16 active days. (31000 / 31) * 16 = 16000
        result.EmployeeResult.BaseEarnings.Should().Be(16000m);
        result.EmployeeResult.GrossEarnings.Should().Be(16000m);
        result.EmployeeResult.RequiresReview.Should().BeFalse();
        result
            .LineItems.Should()
            .ContainSingle(l => l.LineType == PayrollLineType.BaseWage && l.Amount == 16000m);
    }

    [Fact]
    public void GrossEarningsCalculator_DailyWageBasis_ShouldMultiplyPayableDays()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Karim",
            LastName = "Mostafa",
            HireDate = new DateTime(2025, 6, 1),
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Daily,
            BaseRate = 600m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 6, 1),
        };

        var attendance = new List<AttendanceRecord>
        {
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 1),
                Status = AttendanceStatus.Present,
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 2),
                Status = AttendanceStatus.Present,
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 3),
                Status = AttendanceStatus.Present,
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 4),
                Status = AttendanceStatus.OnLeave,
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 5),
                Status = AttendanceStatus.Incomplete,
                IsConfirmedAbsence = false,
            },
        };

        var result = _calculator.Calculate(
            staff,
            new[] { comp },
            Array.Empty<CompensationComponent>(),
            attendance,
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        // 4 payable days (3 Present, 1 OnLeave) * 600 = 2400
        result.EmployeeResult.BaseEarnings.Should().Be(2400m);
        result.EmployeeResult.GrossEarnings.Should().Be(2400m);
        result.EmployeeResult.RequiresReview.Should().BeFalse();
    }

    [Fact]
    public void GrossEarningsCalculator_HourlyWageBasis_ShouldMultiplyApprovedHours()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Sara",
            LastName = "Ibrahim",
            HireDate = new DateTime(2025, 3, 1),
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Hourly,
            BaseRate = 150m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 3, 1),
        };

        var attendance = new List<AttendanceRecord>
        {
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 1),
                CheckInTime = new DateTime(2026, 10, 1, 9, 0, 0),
                CheckOutTime = new DateTime(2026, 10, 1, 17, 0, 0), // 8 hours
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 10, 2),
                CheckInTime = new DateTime(2026, 10, 2, 9, 0, 0),
                CheckOutTime = new DateTime(2026, 10, 2, 13, 0, 0), // 4 hours
            },
        };

        var result = _calculator.Calculate(
            staff,
            new[] { comp },
            Array.Empty<CompensationComponent>(),
            attendance,
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        // 12 hours * 150 = 1800
        result.EmployeeResult.BaseEarnings.Should().Be(1800m);
        result.EmployeeResult.GrossEarnings.Should().Be(1800m);
    }

    [Fact]
    public void GrossEarningsCalculator_AllowancesAndDeductions_ShouldAddToGrossAndTrackDeductions()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Nabil",
            HireDate = new DateTime(2025, 1, 1),
        };
        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 10000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        var components = new List<CompensationComponent>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                Category = CompensationComponentCategory.Allowance,
                Frequency = CompensationComponentFrequency.MonthlyRecurring,
                Title = "Transport Allowance",
                Amount = 1500m,
                EffectiveFrom = new DateOnly(2026, 1, 1),
                Status = CompensationComponentStatus.Active,
            },
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                Category = CompensationComponentCategory.Bonus,
                Frequency = CompensationComponentFrequency.OneTime,
                Title = "Q3 Performance Bonus",
                Amount = 2500m,
                EffectiveFrom = new DateOnly(2026, 10, 15),
                Status = CompensationComponentStatus.Active,
            },
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                Category = CompensationComponentCategory.Deduction,
                Frequency = CompensationComponentFrequency.MonthlyRecurring,
                Title = "Advance Recovery",
                Amount = 1000m,
                EffectiveFrom = new DateOnly(2026, 10, 1),
                Status = CompensationComponentStatus.Active,
            },
        };

        var result = _calculator.Calculate(
            staff,
            new[] { comp },
            components,
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        result.EmployeeResult.BaseEarnings.Should().Be(10000m);
        result.EmployeeResult.RecurringAllowances.Should().Be(1500m);
        result.EmployeeResult.OneOffEarnings.Should().Be(2500m);
        result.EmployeeResult.RecordedDeductions.Should().Be(1000m);

        // Gross = Base (10000) + Recurring (1500) + OneOff (2500) = 14000. Deductions do not reduce gross.
        result.EmployeeResult.GrossEarnings.Should().Be(14000m);
        result.EmployeeResult.RequiresReview.Should().BeTrue();
    }

    [Fact]
    public void GrossEarningsCalculator_MissingCompensation_ShouldFlagRequiresReview()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Hany",
            LastName = "Fouad",
            HireDate = new DateTime(2025, 1, 1),
        };

        var result = _calculator.Calculate(
            staff,
            Array.Empty<CompensationRecord>(),
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 31),
            _runId
        );

        result.EmployeeResult.GrossEarnings.Should().Be(0m);
        result.EmployeeResult.RequiresReview.Should().BeTrue();
        result.EmployeeResult.ReviewReason.Should().Contain("No active compensation record");
    }

    [Fact]
    public async Task CreatePayrollPeriod_WhenPeriodDoesNotExist_ShouldSucceed()
    {
        _periodRepository
            .GetByYearAndMonthAsync(2026, 11, Arg.Any<CancellationToken>())
            .Returns((PayrollPeriod?)null);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new CreatePayrollPeriodCommandHandler(
            _periodRepository,
            _unitOfWork,
            _idEncryption,
            _periodLogger,
            _currentUser,
            scopeResolver
        );

        var command = new CreatePayrollPeriodCommand(new CreatePayrollPeriodRequest(2026, 11));
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Year.Should().Be(2026);
        result.Value.Month.Should().Be(11);
        result.Value.StartDate.Should().Be(new DateOnly(2026, 11, 1));
        result.Value.EndDate.Should().Be(new DateOnly(2026, 11, 30));

        await _periodRepository
            .Received(1)
            .AddAsync(Arg.Any<PayrollPeriod>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetPayrollRuns_WhenCallerLacksSensitivePermission_ShouldRedactMonetaryTotals()
    {
        _currentUser.HasPermission("payroll.view-sensitive").Returns(false);
        _currentUser.HasPermission("compensation.view").Returns(false);

        var period = new PayrollPeriod
        {
            Id = _periodId,
            TenantId = _tenantId,
            Name = "October 2026",
            Year = 2026,
            Month = 10,
        };
        var run = new PayrollRun
        {
            Id = _runId,
            TenantId = _tenantId,
            PayrollPeriodId = _periodId,
            PayrollPeriod = period,
            RunNumber = "PR-2026-10-01",
            TotalGrossEarnings = 550000m,
            TotalNetPayable = 550000m,
            TotalEmployeesCount = 25,
            NeedsReviewCount = 2,
            Status = PayrollRunStatus.NeedsReview,
        };

        _runRepository
            .ListRunsAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<PayrollRun> { run });

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetPayrollRunsQueryHandler(
            _runRepository,
            _currentUser,
            _idEncryption,
            scopeResolver
        );
        var result = await handler.Handle(new GetPayrollRunsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value!.First();
        item.IsRedacted.Should().BeTrue();
        item.TotalGrossEarnings.Should().BeNull();
        item.TotalNetPayable.Should().BeNull();
        item.TotalEmployeesCount.Should().Be(25);
    }
}
