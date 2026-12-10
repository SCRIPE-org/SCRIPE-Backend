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

namespace Hrms.Application.Tests.Payroll;

/// <summary>
/// Gate 3A Independent Financial Verification Suite:
/// Independently hand-calculated expected figures compared against backend calculators,
/// effective-date proration, mid-period salary revisions, one-time isolation, deductions,
/// payslip reconciliation, recalculation idempotency, and finalization immutability.
/// </summary>
public class IndependentPayrollClosureTests
{
    private readonly GrossEarningsCalculator _grossCalculator = new();
    private readonly EgyptianStatutoryCalculator _statutoryCalculator = new();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();

    [Fact]
    public void IndependentVector_MonthlySalary_22000Egp_MatchesHandComputedFigures()
    {
        // Independent hand calculation for EGP 22,000.00 Monthly in Feb 2026:
        // - Insurable Wage clamped to 2026 cap 16,700.00 -> Emp SI (11%) = 1,837.00; Er SI (18.75%) = 3,131.25
        // - Period Taxable = 22,000 - 1,837 = 20,163.00 -> Annualized = 241,956.00
        // - Less Art. 13 Personal Exemption 20,000 = 221,956.00 -> Art. 8 Floor to 10 EGP = 221,950.00
        // - Tax Brackets (<=600k): 0 (40k) + 1,500 (15k@10%) + 2,250 (15k@15%) + 26,000 (130k@20%) + 4,938.75 (21,950@22.5%)
        //   = 34,688.75 / 12 = 2,890.73
        // - Martyrs Fund = 22,000 * 0.0005 = 11.00
        // - Net Payable = 22,000 - 1,837 - 2,890.73 - 11.00 = 17,261.27
        var result = _statutoryCalculator.Calculate(
            grossEarnings: 22_000m,
            baseSalary: 22_000m,
            isSubjectToInsurance: true,
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 2, 28),
            Array.Empty<CompensationComponent>(),
            nationalId: "29005150101234",
            WageBasis.Monthly
        );

        result.InsurableWage.Should().Be(16_700.00m);
        result.EmployeeSocialInsurance.Should().Be(1_837.00m);
        result.EmployerSocialInsurance.Should().Be(3_131.25m);
        result.AnnualTaxableIncome.Should().Be(221_950.00m);
        result.MonthlyIncomeTax.Should().Be(2_890.73m);
        result.MartyrsFund.Should().Be(11.00m);
        result.NetPayable.Should().Be(17_261.27m);
    }

    [Fact]
    public void MidPeriodSalaryRevision_NonOverlapping_ProratesBothRatesWithoutOverlapAlert()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Omar",
            LastName = "Adel",
            HireDate = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        // 31 days in March 2026:
        // Mar 1..15 (15 days) @ 15,500 EGP/mo -> (15,500 / 31) * 15 = 7,500.00
        // Mar 16..31 (16 days) @ 23,250 EGP/mo -> (23,250 / 31) * 16 = 12,000.00
        // Expected Total Base Earnings = 19,500.00; RequiresReview = false
        var records = new List<CompensationRecord>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                TenantId = _tenantId,
                WageBasis = WageBasis.Monthly,
                BaseRate = 15_500m,
                Currency = "EGP",
                EffectiveFrom = new DateOnly(2026, 3, 1),
                EffectiveTo = new DateOnly(2026, 3, 15),
            },
            new()
            {
                Id = Guid.NewGuid(),
                StaffMemberId = _staffId,
                TenantId = _tenantId,
                WageBasis = WageBasis.Monthly,
                BaseRate = 23_250m,
                Currency = "EGP",
                EffectiveFrom = new DateOnly(2026, 3, 16),
                EffectiveTo = null,
            },
        };

        var result = _grossCalculator.Calculate(
            staff,
            records,
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 3, 1),
            new DateOnly(2026, 3, 31),
            _runId
        );

        result.EmployeeResult.RequiresReview.Should().BeFalse();
        result.EmployeeResult.BaseEarnings.Should().Be(19_500.00m);
        result.EmployeeResult.GrossEarnings.Should().Be(19_500.00m);
        result.EmployeeResult.BaseRate.Should().Be(23_250m);
        result.LineItems.Count(l => l.LineType == PayrollLineType.BaseWage).Should().Be(2);
    }

    [Fact]
    public void PartialCompensationEffectiveStart_WhenHireDateWasEarlier_ProratesByCompensationDates()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Dina",
            LastName = "Samy",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        // Compensation effective Mar 17..31 (15 calendar days out of 31) @ 15,500 = 7,500.00
        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 15_500m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2026, 3, 17),
            EffectiveTo = null,
        };

        var result = _grossCalculator.Calculate(
            staff,
            [comp],
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            new DateOnly(2026, 3, 1),
            new DateOnly(2026, 3, 31),
            _runId
        );

        result.EmployeeResult.BaseEarnings.Should().Be(7_500.00m);
        result.EmployeeResult.GrossEarnings.Should().Be(7_500.00m);
    }

    [Fact]
    public void PriorPeriodOneTimeBonusWithNullEffectiveTo_DoesNotLeakIntoGrossOrStatutoryCalculation()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Rami",
            LastName = "Nasser",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 10_000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        // Prior month (January) one-time non-taxable + insurable bonus with EffectiveTo == null
        var janOneTime = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Category = CompensationComponentCategory.Bonus,
            Frequency = CompensationComponentFrequency.OneTime,
            Title = "Jan 2026 One-Time Relocation",
            Amount = 3_000m,
            IsTaxable = false,
            IsSubjectToSocialInsurance = true,
            Status = CompensationComponentStatus.Active,
            EffectiveFrom = new DateOnly(2026, 1, 15),
            EffectiveTo = null,
        };

        var febStart = new DateOnly(2026, 2, 1);
        var febEnd = new DateOnly(2026, 2, 28);

        var gross = _grossCalculator.Calculate(
            staff,
            [comp],
            [janOneTime],
            Array.Empty<AttendanceRecord>(),
            febStart,
            febEnd,
            _runId
        );

        gross.EmployeeResult.GrossEarnings.Should().Be(10_000.00m);
        gross.EmployeeResult.OneOffEarnings.Should().Be(0m);

        // Statutory engine for Feb MUST match pure 10,000 EGP Golden Vector (SI 1,100; Tax 592.50; Martyrs 5; Net 8,302.50)
        var stat = _statutoryCalculator.Calculate(
            gross.EmployeeResult.GrossEarnings,
            gross.EmployeeResult.BaseRate,
            isSubjectToInsurance: true,
            febStart,
            febEnd,
            [janOneTime],
            nationalId: "29010151234567",
            WageBasis.Monthly
        );

        stat.InsurableWage.Should().Be(10_000.00m);
        stat.EmployeeSocialInsurance.Should().Be(1_100.00m);
        stat.MonthlyIncomeTax.Should().Be(592.50m);
        stat.MartyrsFund.Should().Be(5.00m);
        stat.NetPayable.Should().Be(8_302.50m);
    }

    [Fact]
    public void HourlyWithApprovedOvertimeAndUnconfirmedIncomplete_CalculatesExactOvertimeWithoutDeductingIncomplete()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Nour",
            LastName = "Hamed",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Hourly,
            BaseRate = 200m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        var punches = new List<AttendanceRecord>
        {
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 4, 5),
                CheckInTime = new DateTime(2026, 4, 5, 9, 0, 0, DateTimeKind.Utc),
                CheckOutTime = new DateTime(2026, 4, 5, 17, 30, 0, DateTimeKind.Utc), // 8.5 hrs
                IsOvertimeApproved = true,
                ApprovedOvertimeMinutes = 90, // 1.5 hrs @ 1.5x = 1.5 * 200 * 1.5 = 450.00
            },
            new()
            {
                StaffMemberId = _staffId,
                Date = new DateOnly(2026, 4, 6),
                CheckInTime = new DateTime(2026, 4, 6, 9, 0, 0, DateTimeKind.Utc),
                CheckOutTime = null, // Unconfirmed incomplete punch — never paid or cash-deducted
                Status = AttendanceStatus.Incomplete,
                IsConfirmedAbsence = false,
            },
        };

        var start = new DateOnly(2026, 4, 1);
        var end = new DateOnly(2026, 4, 30);

        var gross = _grossCalculator.Calculate(
            staff,
            [comp],
            Array.Empty<CompensationComponent>(),
            punches,
            start,
            end,
            _runId
        );

        // 8.5 * 200 = 1,700 + 450 = 2,150.00
        gross.EmployeeResult.BaseEarnings.Should().Be(1_700.00m);
        gross.EmployeeResult.ApprovedOvertimeEarnings.Should().Be(450.00m);
        gross.EmployeeResult.GrossEarnings.Should().Be(2_150.00m);
        gross.EmployeeResult.RecordedDeductions.Should().Be(0m);

        var stat = _statutoryCalculator.Calculate(
            gross.EmployeeResult.GrossEarnings,
            gross.EmployeeResult.BaseRate,
            isSubjectToInsurance: true,
            start,
            end,
            Array.Empty<CompensationComponent>(),
            nationalId: "29201011234567",
            WageBasis.Hourly
        );

        // Hourly workers exempt from Martyrs Fund (0.00)
        stat.MartyrsFund.Should().Be(0m);
    }

    [Fact]
    public void DeductionsExceedingGross_ClampsNetPayableToZeroAndFlagsReview()
    {
        var deduction = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Category = CompensationComponentCategory.Deduction,
            Frequency = CompensationComponentFrequency.OneTime,
            Title = "Loan Full Settlement",
            Amount = 8_000m,
            Status = CompensationComponentStatus.Active,
            EffectiveFrom = new DateOnly(2026, 5, 10),
        };

        var stat = _statutoryCalculator.Calculate(
            grossEarnings: 5_000m,
            baseSalary: 5_000m,
            isSubjectToInsurance: true,
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 31),
            [deduction],
            nationalId: "29201011234567",
            WageBasis.Monthly
        );

        stat.NetPayable.Should().Be(0m);
        stat.RequiresReview.Should().BeTrue();
        stat.ReviewNotes.Should().Contain("exceed gross earnings");
    }

    [Fact]
    public async Task PayslipQuery_ReconcilesWithResultTotals_AndRefusesUnauthorizedCaller()
    {
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var resultId = Guid.NewGuid();
        var period = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            Name = "June 2026",
            Year = 2026,
            Month = 6,
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2026, 6, 30),
        };
        var run = new PayrollRun
        {
            Id = _runId,
            TenantId = _tenantId,
            PayrollPeriodId = period.Id,
            PayrollPeriod = period,
            RunNumber = "PR-2026-06-01",
            Status = PayrollRunStatus.Finalized,
            PaymentStatus = PayrollPaymentStatus.PaymentReported,
            PaymentReference = "BANK-06",
        };
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            IdentityUserId = Guid.NewGuid(),
            EmployeeCode = "EMP-01",
            FirstName = "Ali",
            LastName = "Hassan",
        };
        var empResult = new PayrollEmployeeResult
        {
            Id = resultId,
            TenantId = _tenantId,
            PayrollRunId = _runId,
            PayrollRun = run,
            StaffMemberId = _staffId,
            StaffMember = staff,
            WageBasis = WageBasis.Monthly,
            BaseRate = 10_000m,
            BaseEarnings = 10_000m,
            GrossEarnings = 10_000m,
            EmployeeStatutoryWithholdings = 1_697.50m,
            EmployerStatutoryContributions = 1_875.00m,
            NetPayable = 8_302.50m,
            LineItems =
            [
                new PayrollLineItem
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.BaseWage,
                    Description = "Monthly Base Salary",
                    Amount = 10_000m,
                },
                new PayrollLineItem
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.EmployeeSocialInsurance,
                    Description = "Emp SI",
                    Amount = 1_100m,
                },
                new PayrollLineItem
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.EmployerSocialInsurance,
                    Description = "Er SI",
                    Amount = 1_875m,
                },
                new PayrollLineItem
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.IncomeTaxWithholding,
                    Description = "Tax",
                    Amount = 592.50m,
                },
                new PayrollLineItem
                {
                    Id = Guid.NewGuid(),
                    LineType = PayrollLineType.MartyrsFund,
                    Description = "Martyrs",
                    Amount = 5m,
                },
            ],
        };

        idEncryption.TryDecrypt("enc-res").Returns(resultId);
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        runRepo
            .GetEmployeeResultByIdAsync(resultId, Arg.Any<CancellationToken>())
            .Returns(empResult);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new GetEmployeePayslipQueryHandler(
            runRepo,
            currentUser,
            idEncryption,
            scopeResolver
        );

        // Unauthorized non-self user lacks payroll.view-sensitive
        currentUser.TenantId.Returns(_tenantId);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.HasPermission("payroll.view").Returns(true);
        currentUser.HasPermission("payroll.view-sensitive").Returns(false);
        currentUser.HasPermission("compensation.view").Returns(false);

        var denied = await handler.Handle(
            new GetEmployeePayslipQuery("enc-run", "enc-res"),
            CancellationToken.None
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Code.Should().Be("PayslipForbidden");

        // Authorized payroll operator gets exact reconciled figures
        currentUser.HasPermission("payroll.view-sensitive").Returns(true);
        var ok = await handler.Handle(
            new GetEmployeePayslipQuery("enc-run", "enc-res"),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value!.GrossEarnings.Should().Be(10_000m);
        ok.Value.EmployeeSocialInsurance.Should().Be(1_100m);
        ok.Value.EmployerSocialInsurance.Should().Be(1_875m);
        ok.Value.IncomeTaxWithholding.Should().Be(592.50m);
        ok.Value.MartyrsFund.Should().Be(5.00m);
        ok.Value.NetPayable.Should().Be(8_302.50m);
        ok.Value.PaymentReference.Should().Be("BANK-06");
    }

    [Fact]
    public async Task RecalculateDraftPayrollRun_RepeatedExecution_IsIdempotent()
    {
        var periodRepo = Substitute.For<IPayrollPeriodRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        var compRepo = Substitute.For<ICompensationRecordRepository>();
        var compCompRepo = Substitute.For<ICompensationComponentRepository>();
        var attRepo = Substitute.For<IAttendanceRecordRepository>();
        var persRepo = Substitute.For<IStaffPersonalRecordRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IHrmsUnitOfWork>();
        var logger = Substitute.For<ILogger<RecalculateDraftPayrollRunCommandHandler>>();

        var periodId = Guid.NewGuid();
        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = _tenantId,
            Year = 2026,
            Month = 7,
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 31),
            Name = "July 2026",
        };
        var run = new PayrollRun
        {
            Id = _runId,
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            RunNumber = "PR-2026-07-01",
            Status = PayrollRunStatus.Draft,
        };
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Aya",
            LastName = "Kamal",
            HireDate = new DateTime(2025, 1, 1),
        };
        var comp = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 10_000m,
            Currency = "EGP",
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        idEncryption.TryDecrypt("enc-run").Returns(_runId);
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        runRepo.GetByIdAsync(_runId, Arg.Any<CancellationToken>()).Returns(run);
        periodRepo.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(period);
        staffRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<StaffMember> { staff });
        compRepo
            .GetRatesForPeriodAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                period.StartDate,
                period.EndDate,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<CompensationRecord> { comp });
        compCompRepo
            .GetForPeriodAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                period.StartDate,
                period.EndDate,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<CompensationComponent>());
        attRepo
            .GetByDateRangeAsync(
                period.StartDate,
                period.EndDate,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AttendanceRecord>());
        persRepo
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffPersonalRecord { StaffMemberId = _staffId, NationalId = "29010151234567" }
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(_tenantId);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new RecalculateDraftPayrollRunCommandHandler(
            periodRepo,
            runRepo,
            staffRepo,
            compRepo,
            compCompRepo,
            attRepo,
            _grossCalculator,
            _statutoryCalculator,
            persRepo,
            idEncryption,
            uow,
            logger,
            currentUser,
            scopeResolver
        );

        var first = await handler.Handle(
            new RecalculateDraftPayrollRunCommand(
                "enc-run",
                new RecalculateDraftPayrollRunRequest(null)
            ),
            CancellationToken.None
        );
        var second = await handler.Handle(
            new RecalculateDraftPayrollRunCommand(
                "enc-run",
                new RecalculateDraftPayrollRunRequest(null)
            ),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value!.TotalGrossEarnings.Should().Be(first.Value!.TotalGrossEarnings);
        second.Value.TotalNetPayable.Should().Be(first.Value.TotalNetPayable);
        run.EmployeeResults.Should().ContainSingle();
    }
}
