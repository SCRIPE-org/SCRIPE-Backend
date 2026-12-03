using AstraFlow.Assertions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Xunit;

namespace Hrms.Application.Tests.Payroll;

/// <summary>
/// Task 2 Acceptance Test: Official Egyptian Tax Authority (ETA) Cumulative Payroll Methodology
/// across three consecutive payroll periods for the SAME employee.
/// </summary>
public class OfficialCumulativePayrollTaxVerificationTests
{
    private readonly EgyptianStatutoryCalculator _calculator = new();

    [Fact]
    public void ThreeConsecutivePeriods_SameEmployee_ComputesOfficialCumulativeWithholdingsAccurately()
    {
        var nationalId = "29001011234567";

        // =========================================================================
        // PERIOD 1: JANUARY 2026 (Elapsed month: 1)
        // Gross: 15,000 EGP, Base: 15,000 EGP
        // =========================================================================
        var p1Start = new DateOnly(2026, 1, 1);
        var p1End = new DateOnly(2026, 1, 31);

        var p1Result = _calculator.CalculateCumulative(
            grossEarnings: 15_000.00m,
            baseSalary: 15_000.00m,
            isSubjectToInsurance: true,
            p1Start,
            p1End,
            components: Array.Empty<CompensationComponent>(),
            nationalId,
            elapsedMonthsInTaxYear: 1,
            priorTaxableEarningsYtd: 0m,
            priorTaxWithheldYtd: 0m
        );

        // 1. Period Gross: 15,000.00
        // 2. Employee Social Insurance (11% of 15,000): 1,650.00
        p1Result.InsurableWage.Should().Be(15_000.00m);
        p1Result.EmployeeSocialInsurance.Should().Be(1_650.00m);

        // 3. Cumulative Taxable Earnings: 15,000 - 1,650 = 13,350.00
        p1Result.CumulativeTaxableEarnings.Should().Be(13_350.00m);

        // 4. Annualized Taxable Base: (13,350 / 1) * 12 = 160,200.00
        p1Result.AnnualizedTaxableBase.Should().Be(160_200.00m);
        // Annual Net Taxable Income (less 20,000 exemption, Art. 8 lower 10 rounding): 140,200.00
        p1Result.AnnualTaxableIncome.Should().Be(140_200.00m);

        // 5. Calculated Cumulative Tax Liability:
        // Annual Tax on 140,200 = 0 (40k) + 1,500 (15k) + 2,250 (15k) + 14,040 (70.2k @ 20%) = 17,790.00
        // Cum. Liability for Month 1 = 17,790 * (1 / 12) = 1,482.50
        p1Result.AnnualTaxLiability.Should().Be(17_790.00m);
        p1Result.CumulativeTaxLiability.Should().Be(1_482.50m);

        // 6. Previously Assessed/Withheld Tax: 0.00
        p1Result.PreviouslyAssessedTax.Should().Be(0.00m);

        // 7. Tax Due for Current Period: 1,482.50
        p1Result.MonthlyIncomeTax.Should().Be(1_482.50m);

        // 8. Employee Net Payable: 15,000 - 1,650 - 1,482.50 - 7.50 (Martyrs Fund) = 11,860.00
        p1Result.MartyrsFund.Should().Be(7.50m);
        p1Result.NetPayable.Should().Be(11_860.00m);

        // =========================================================================
        // PERIOD 2: FEBRUARY 2026 (Elapsed months: 2)
        // Salary increased to 20,000 EGP gross
        // =========================================================================
        var p2Start = new DateOnly(2026, 2, 1);
        var p2End = new DateOnly(2026, 2, 28);

        var p2Result = _calculator.CalculateCumulative(
            grossEarnings: 20_000.00m,
            baseSalary: 20_000.00m,
            isSubjectToInsurance: true,
            p2Start,
            p2End,
            components: Array.Empty<CompensationComponent>(),
            nationalId,
            elapsedMonthsInTaxYear: 2,
            priorTaxableEarningsYtd: p1Result.CumulativeTaxableEarnings,
            priorTaxWithheldYtd: p1Result.MonthlyIncomeTax
        );

        // 1. Period Gross: 20,000.00
        // 2. Employee Social Insurance (11% of 16,700 cap): 1,837.00
        p2Result.InsurableWage.Should().Be(16_700.00m);
        p2Result.EmployeeSocialInsurance.Should().Be(1_837.00m);

        // 3. Cumulative Taxable Earnings: 13,350.00 + (20,000 - 1,837 = 18,163.00) = 31,513.00
        p2Result.CumulativeTaxableEarnings.Should().Be(31_513.00m);

        // 4. Annualized Taxable Base: (31,513.00 / 2) * 12 = 189,078.00
        p2Result.AnnualizedTaxableBase.Should().Be(189_078.00m);
        // Annual Net Taxable Income: 189,078 - 20,000 = 169,078 -> Art. 8 lower 10 rounding = 169,070.00
        p2Result.AnnualTaxableIncome.Should().Be(169_070.00m);

        // 5. Calculated Cumulative Tax Liability:
        // Annual Tax on 169,070 = 0 (40k) + 1,500 (15k) + 2,250 (15k) + 19,814 (99,070 @ 20%) = 23,564.00
        // Cum. Liability for Month 2 = 23,564.00 * (2 / 12) = 3,927.33
        p2Result.AnnualTaxLiability.Should().Be(23_564.00m);
        p2Result.CumulativeTaxLiability.Should().Be(3_927.33m);

        // 6. Previously Assessed/Withheld Tax (Month 1): 1,482.50
        p2Result.PreviouslyAssessedTax.Should().Be(1_482.50m);

        // 7. Tax Due for Current Period: 3,927.33 - 1,482.50 = 2,444.83
        p2Result.MonthlyIncomeTax.Should().Be(2_444.83m);

        // 8. Employee Net Payable: 20,000 - 1,837 - 2,444.83 - 10.00 (Martyrs Fund) = 15,708.17
        p2Result.MartyrsFund.Should().Be(10.00m);
        p2Result.NetPayable.Should().Be(15_708.17m);

        // =========================================================================
        // PERIOD 3: MARCH 2026 (Elapsed months: 3)
        // Base: 20,000 EGP + One-time performance bonus: 5,000 EGP = 25,000 EGP gross
        // =========================================================================
        var p3Start = new DateOnly(2026, 3, 1);
        var p3End = new DateOnly(2026, 3, 31);

        var bonusComponent = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            Category = CompensationComponentCategory.Bonus,
            Frequency = CompensationComponentFrequency.OneTime,
            Title = "Q1 Performance Bonus",
            Amount = 5_000.00m,
            IsTaxable = true,
            IsSubjectToSocialInsurance = false,
            Status = CompensationComponentStatus.Active,
            EffectiveFrom = p3Start,
            EffectiveTo = p3End,
        };

        var p3Result = _calculator.CalculateCumulative(
            grossEarnings: 25_000.00m,
            baseSalary: 20_000.00m,
            isSubjectToInsurance: true,
            p3Start,
            p3End,
            components: new[] { bonusComponent },
            nationalId,
            elapsedMonthsInTaxYear: 3,
            priorTaxableEarningsYtd: p2Result.CumulativeTaxableEarnings,
            priorTaxWithheldYtd: p1Result.MonthlyIncomeTax + p2Result.MonthlyIncomeTax
        );

        // 1. Period Gross: 25,000.00
        // 2. Employee Social Insurance (11% of 16,700 cap): 1,837.00
        p3Result.InsurableWage.Should().Be(16_700.00m);
        p3Result.EmployeeSocialInsurance.Should().Be(1_837.00m);

        // 3. Cumulative Taxable Earnings: 31,513.00 + (25,000 - 1,837 = 23,163.00) = 54,676.00
        p3Result.CumulativeTaxableEarnings.Should().Be(54_676.00m);

        // 4. Annualized Taxable Base: (54,676.00 / 3) * 12 = 54,676.00 * 4 = 218,704.00
        p3Result.AnnualizedTaxableBase.Should().Be(218_704.00m);
        // Annual Net Taxable Income: 218,704 - 20,000 = 198,704 -> Art. 8 lower 10 rounding = 198,700.00
        p3Result.AnnualTaxableIncome.Should().Be(198_700.00m);

        // 5. Calculated Cumulative Tax Liability:
        // Annual Tax on 198,700 = 0 (40k) + 1,500 (15k) + 2,250 (15k) + 25,740 (128,700 @ 20%) = 29,490.00
        // Cum. Liability for Month 3 = 29,490.00 * (3 / 12) = 29,490.00 / 4 = 7,372.50
        p3Result.AnnualTaxLiability.Should().Be(29_490.00m);
        p3Result.CumulativeTaxLiability.Should().Be(7_372.50m);

        // 6. Previously Assessed/Withheld Tax (Month 1 + Month 2): 1,482.50 + 2,444.83 = 3,927.33
        p3Result.PreviouslyAssessedTax.Should().Be(3_927.33m);

        // 7. Tax Due for Current Period: 7,372.50 - 3,927.33 = 3,445.17
        p3Result.MonthlyIncomeTax.Should().Be(3_445.17m);

        // 8. Employee Net Payable: 25,000 - 1,837 - 3,445.17 - 12.50 (Martyrs Fund) = 19,705.33
        p3Result.MartyrsFund.Should().Be(12.50m);
        p3Result.NetPayable.Should().Be(19_705.33m);
    }
}
