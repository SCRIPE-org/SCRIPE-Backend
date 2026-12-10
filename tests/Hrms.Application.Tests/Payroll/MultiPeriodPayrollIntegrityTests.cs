using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Payroll;

/// <summary>
/// Gate 2 Acceptance Suite: Multi-Period Payroll Integrity across consecutive periods,
/// mid-year increases, bonuses, mid-period hires, unpaid leave adjustments, and immutability.
/// </summary>
public class MultiPeriodPayrollIntegrityTests
{
    private readonly EgyptianStatutoryCalculator _statutoryCalculator = new();
    private readonly GrossEarningsCalculator _grossCalculator = new();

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
    private readonly IStaffPersonalRecordRepository _personalRecordRepository =
        Substitute.For<IStaffPersonalRecordRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILogger<RecalculateDraftPayrollRunCommandHandler> _recalcLogger =
        Substitute.For<ILogger<RecalculateDraftPayrollRunCommandHandler>>();
    private readonly ILogger<FinalizePayrollRunCommandHandler> _finalizeLogger = Substitute.For<
        ILogger<FinalizePayrollRunCommandHandler>
    >();

    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _periodId = Guid.NewGuid();
    private readonly Guid _runId = Guid.NewGuid();

    public MultiPeriodPayrollIntegrityTests()
    {
        _currentUser.Username.Returns("staging.auditor@scripe-dev.local");
        _currentUser.HasPermission("payroll.view-sensitive").Returns(true);
        _currentUser.HasPermission("compensation.view").Returns(true);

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
    public void Period1_StableMonthlyCompensation_ComputesExpectedStatutoryDeductions()
    {
        // Arrange: Period 1 (Jan 2026) - Base Salary: 15,000 EGP
        var gross = 15_000m;
        var baseSalary = 15_000m;
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = new DateOnly(2026, 1, 31);
        var nationalId = "29001011234567";

        // Act
        var result = _statutoryCalculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            startDate,
            endDate,
            components: Array.Empty<CompensationComponent>(),
            nationalId
        );

        // Assert
        // Insurable wage is 15,000 (within 2,700 - 16,700)
        result.InsurableWage.Should().Be(15_000m);
        result.EmployeeSocialInsurance.Should().Be(1_650.00m); // 11%
        result.EmployerSocialInsurance.Should().Be(2_812.50m); // 18.75%

        // Annualized Tax:
        // Annual Gross = 180,000; Annual SI = 19,800; Exemption = 20,000 => Taxable = 140,200
        result.AnnualTaxableIncome.Should().Be(140_200.00m);
        // Tax = 0 (40k) + 1,500 (15k) + 2,250 (15k) + (70,200 * 0.20 = 14,040) = 17,790 / 12 = 1,482.50
        result.MonthlyIncomeTax.Should().Be(1_482.50m);

        // Martyrs Fund = 0.05% of 15,000 = 7.50
        result.MartyrsFund.Should().Be(7.50m);

        // Net Payable = 15,000 - 1,650 - 1,482.50 - 7.50 = 11,860.00
        result.NetPayable.Should().Be(11_860.00m);
        result.RequiresReview.Should().BeFalse();
    }

    [Fact]
    public void Period2_MidYearSalaryIncrease_CapsSocialInsuranceAt2026Limit()
    {
        // Arrange: Period 2 (Feb 2026) - Salary raised from 15,000 to 20,000 EGP
        var gross = 20_000m;
        var baseSalary = 20_000m;
        var startDate = new DateOnly(2026, 2, 1);
        var endDate = new DateOnly(2026, 2, 28);
        var nationalId = "29001011234567";

        // Act
        var result = _statutoryCalculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            startDate,
            endDate,
            components: Array.Empty<CompensationComponent>(),
            nationalId
        );

        // Assert
        // Insurable wage is capped at 16,700 EGP (2026 statutory cap)
        result.InsurableWage.Should().Be(16_700.00m);
        result.EmployeeSocialInsurance.Should().Be(1_837.00m); // 11% of 16,700
        result.EmployerSocialInsurance.Should().Be(3_131.25m); // 18.75% of 16,700

        // Annualized Tax:
        // Annual Gross = 240,000; Annual SI = 22,044; Exemption = 20,000 => Raw Taxable = 197,956
        // Article 8 mandate: rounded down to lower 10 EGP = 197,950
        result.AnnualTaxableIncome.Should().Be(197_950.00m);
        // Tax = 0 (40k) + 1,500 (15k) + 2,250 (15k) + (127,950 * 0.20 = 25,590) = 29,340 / 12 = 2,445.00
        result.MonthlyIncomeTax.Should().Be(2_445.00m);

        // Martyrs Fund = 0.05% of 20,000 = 10.00
        result.MartyrsFund.Should().Be(10.00m);

        // Net Payable = 20,000 - 1,837 - 2,445 - 10 = 15,708.00
        result.NetPayable.Should().Be(15_708.00m);
        result.RequiresReview.Should().BeFalse();
    }

    [Fact]
    public void Period3_OneTimeBonus_CorrectlyExpandsTaxableBaseWhileMaintainingSICap()
    {
        // Arrange: Period 3 (Mar 2026) - Base 20,000 + One-time performance bonus 5,000
        var gross = 25_000m;
        var baseSalary = 20_000m;
        var startDate = new DateOnly(2026, 3, 1);
        var endDate = new DateOnly(2026, 3, 31);
        var nationalId = "29001011234567";

        var bonusComponent = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Category = CompensationComponentCategory.Bonus,
            Frequency = CompensationComponentFrequency.OneTime,
            Title = "Q1 Performance Bonus",
            Amount = 5_000m,
            IsTaxable = true,
            IsSubjectToSocialInsurance = false, // Bonus not part of base insurable wage
            Status = CompensationComponentStatus.Active,
            EffectiveFrom = startDate,
            EffectiveTo = endDate,
        };

        // Act
        var result = _statutoryCalculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            startDate,
            endDate,
            components: new[] { bonusComponent },
            nationalId
        );

        // Assert
        // Insurable wage remains capped at 16,700 EGP
        result.InsurableWage.Should().Be(16_700.00m);
        result.EmployeeSocialInsurance.Should().Be(1_837.00m);

        // Annualized Tax:
        // Annual Gross = 300,000; Annual SI = 22,044; Exemption = 20,000 => Raw Taxable = 257,956
        // Article 8 lower 10: 257,950
        result.AnnualTaxableIncome.Should().Be(257_950.00m);
        // Tax: 0 (40k) + 1,500 (15k) + 2,250 (15k) + 26,000 (130k) + (57,950 * 0.225 = 13,038.75) = 42,788.75 / 12 = 3,565.73
        result.MonthlyIncomeTax.Should().Be(3_565.73m);

        // Martyrs Fund = 0.05% of 25,000 = 12.50
        result.MartyrsFund.Should().Be(12.50m);

        // Net Payable = 25,000 - 1,837 - 3,565.73 - 12.50 = 19,584.77
        result.NetPayable.Should().Be(19_584.77m);
        result.RequiresReview.Should().BeFalse();
    }

    [Fact]
    public void Period4_MidPeriodHire_ProratesGrossEarningsAccurately()
    {
        // Arrange: Period 4 (April 2026) - Joined on April 16 (15 active calendar days out of 30)
        var staff = new StaffMember
        {
            Id = _staffId,
            EmployeeCode = "EMP-MID",
            FirstName = "Karim",
            LastName = "Nabil",
            HireDate = new DateTime(2026, 4, 16, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
        };

        var compRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 20_000m,
            EffectiveFrom = new DateOnly(2026, 4, 16),
        };

        var periodStart = new DateOnly(2026, 4, 1);
        var periodEnd = new DateOnly(2026, 4, 30);

        // Act
        var calcResult = _grossCalculator.Calculate(
            staff,
            new[] { compRecord },
            Array.Empty<CompensationComponent>(),
            Array.Empty<AttendanceRecord>(),
            periodStart,
            periodEnd,
            _runId
        );

        // Assert
        // Proration: 15 active days out of 30 days = 50% of 20,000 = 10,000 EGP
        calcResult.EmployeeResult.GrossEarnings.Should().Be(10_000.00m);
        calcResult.EmployeeResult.BaseEarnings.Should().Be(10_000.00m);
    }

    [Fact]
    public void Period5_AttendanceUnpaidLeaveDeduction_ReducesGrossEarningsAndTaxableBase()
    {
        // Arrange: Period 5 (May 2026) - Monthly base 20,000 with 3 days unpaid leave / unauthorized absence
        var staff = new StaffMember
        {
            Id = _staffId,
            EmployeeCode = "EMP-LEAVE",
            FirstName = "Youssef",
            LastName = "Sherif",
            HireDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
        };

        var compRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            WageBasis = WageBasis.Monthly,
            BaseRate = 20_000m,
            EffectiveFrom = new DateOnly(2025, 1, 1),
        };

        var periodStart = new DateOnly(2026, 5, 1);
        var periodEnd = new DateOnly(2026, 5, 31);

        // Daily deduction component for 3 days absence: (20,000 / 30) * 3 = 2,000 EGP deduction
        var unpaidLeaveDeduction = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Category = CompensationComponentCategory.Deduction,
            Frequency = CompensationComponentFrequency.OneTime,
            Title = "Unpaid Leave (3 days)",
            Amount = 2_000m,
            IsTaxable = false,
            IsSubjectToSocialInsurance = false,
            Status = CompensationComponentStatus.Active,
            EffectiveFrom = periodStart,
            EffectiveTo = periodEnd,
        };

        // Act
        var result = _statutoryCalculator.Calculate(
            grossEarnings: 18_000m, // 20,000 - 2,000 unpaid leave
            baseSalary: 18_000m,
            isSubjectToInsurance: true,
            periodStart,
            periodEnd,
            components: new[] { unpaidLeaveDeduction },
            nationalId: "29001011234567"
        );

        // Assert
        result.InsurableWage.Should().Be(16_700.00m); // Still above 16,700 cap
        result.EmployeeSocialInsurance.Should().Be(1_837.00m);
        result.TotalAuthorizedDeductions.Should().Be(2_000.00m);
        // Annual gross = 216,000; Annual SI = 22,044; Exemption = 20,000 => Raw Taxable = 173,956 -> 173,950
        result.AnnualTaxableIncome.Should().Be(173_950.00m);
        // Tax = 0 (40k) + 1,500 (15k) + 2,250 (15k) + (103,950 * 0.20 = 20,790) = 24,540 / 12 = 2,045.00
        result.MonthlyIncomeTax.Should().Be(2_045.00m);
        // Martyrs Fund on 18,000 gross = 9.00
        result.MartyrsFund.Should().Be(9.00m);
        // Net Payable = 18,000 - 1,837 - 2,045 - 9 - 2,000 = 12,109.00
        result.NetPayable.Should().Be(12_109.00m);
    }

    [Fact]
    public async Task FinalizedPayrollRun_CannotBeRecalculated_EnforcesStrictImmutability()
    {
        // Arrange
        var finalizedRun = new PayrollRun
        {
            Id = _runId,
            PayrollPeriodId = _periodId,
            RunNumber = "PR-2026-01-01",
            Status = PayrollRunStatus.Finalized,
            FinalizedAtUtc = DateTimeOffset.UtcNow,
            FinalizedBy = "Auditor",
        };

        _runRepository.GetByIdAsync(_runId, Arg.Any<CancellationToken>()).Returns(finalizedRun);

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new RecalculateDraftPayrollRunCommandHandler(
            _periodRepository,
            _runRepository,
            _staffRepository,
            _compensationRepository,
            _componentRepository,
            _attendanceRepository,
            _grossCalculator,
            _statutoryCalculator,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _recalcLogger,
            _currentUser,
            scopeResolver
        );

        var command = new RecalculateDraftPayrollRunCommand(
            $"enc-{_runId}",
            new RecalculateDraftPayrollRunRequest(null)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("RunFinalized");
        result.Error.Message.Should().Contain("Finalized payroll runs are immutable");
    }
}
