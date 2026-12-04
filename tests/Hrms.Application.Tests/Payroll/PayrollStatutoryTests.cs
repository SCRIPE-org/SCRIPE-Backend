using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Xunit;

namespace Hrms.Application.Tests.Payroll;

public class PayrollStatutoryTests
{
    private readonly EgyptianStatutoryCalculator _calculator = new();

    [Fact]
    public void Calculate_StandardEmployee_EGP10000_MatchesGoldenVector1()
    {
        // Vector 1 from official EGYPT_PAYROLL_STATUTORY_RULES_2026.md
        var gross = 10_000m;
        var baseSalary = 10_000m;
        var startDate = new DateOnly(2026, 10, 1);
        var endDate = new DateOnly(2026, 10, 31);
        var nationalId = "29010151234567";

        var result = _calculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            startDate,
            endDate,
            components: Array.Empty<CompensationComponent>(),
            nationalId
        );

        // 1. Insurable Wage within 2026 bounds (2,700 - 16,700)
        Assert.Equal(10_000m, result.InsurableWage);
        Assert.Equal(1_100.00m, result.EmployeeSocialInsurance); // 11%
        Assert.Equal(1_875.00m, result.EmployerSocialInsurance); // 18.75%

        // 2. Annual Taxable Income & Monthly Withholding
        // Annual Gross = 120,000; Annual Ins = 13,200; Exemption = 20,000 => Taxable = 86,800
        Assert.Equal(86_800.00m, result.AnnualTaxableIncome);
        // Annual Tax: 0 (40k) + 1,500 (15k@10%) + 2,250 (15k@15%) + 3,360 (16.8k@20%) = 7,110 / 12 = 592.50
        Assert.Equal(592.50m, result.MonthlyIncomeTax);

        // 3. Martyrs Fund: 0.05% of 10,000 = 5.00
        Assert.Equal(5.00m, result.MartyrsFund);

        // 4. Net Payable: 10,000 - 1,100 - 592.50 - 5 = 8,302.50
        Assert.Equal(8_302.50m, result.NetPayable);

        Assert.False(result.RequiresReview);
        Assert.Contains(
            result.StatutoryLines,
            l => l.LineType == PayrollLineType.EmployeeSocialInsurance
        );
        Assert.Contains(
            result.StatutoryLines,
            l => l.LineType == PayrollLineType.EmployerSocialInsurance
        );
        Assert.Contains(
            result.StatutoryLines,
            l => l.LineType == PayrollLineType.IncomeTaxWithholding
        );
        Assert.Contains(result.StatutoryLines, l => l.LineType == PayrollLineType.MartyrsFund);
    }

    [Fact]
    public void Calculate_HighEarner_EGP30000_CappedAt2026Max_MatchesGoldenVector2()
    {
        // Vector 2 from official EGYPT_PAYROLL_STATUTORY_RULES_2026.md
        var gross = 30_000m;
        var baseSalary = 30_000m;
        var startDate = new DateOnly(2026, 10, 1);
        var endDate = new DateOnly(2026, 10, 31);
        var nationalId = "28505201234567";

        var result = _calculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            startDate,
            endDate,
            components: Array.Empty<CompensationComponent>(),
            nationalId
        );

        // Insurable Wage capped at 2026 max limit of 16,700 EGP
        Assert.Equal(16_700.00m, result.InsurableWage);
        Assert.Equal(1_837.00m, result.EmployeeSocialInsurance); // 11% of 16,700
        Assert.Equal(3_131.25m, result.EmployerSocialInsurance); // 18.75% of 16,700

        // Annual Gross = 360,000; Annual Ins = 22,044; Exemption = 20,000 => Raw Taxable = 317,956
        // Article 8 statutory mandate: 317,956 rounded down to nearest lower 10 EGP = 317,950
        Assert.Equal(317_950.00m, result.AnnualTaxableIncome);
        // Annual Tax on 317,950: 0 (40k) + 1,500 (15k@10%) + 2,250 (15k@15%) + 26,000 (130k@20%) + 26,538.75 (117,950@22.5%) = 56,288.75 / 12 = 4,690.73
        Assert.Equal(4_690.73m, result.MonthlyIncomeTax);

        // Martyrs Fund: 0.05% of 30,000 = 15.00
        Assert.Equal(15.00m, result.MartyrsFund);

        // Net Payable: 30,000 - 1,837 - 4,690.73 - 15 = 23,457.27
        Assert.Equal(23_457.27m, result.NetPayable);
        Assert.False(result.RequiresReview);
    }

    [Fact]
    public void Calculate_DateEffectiveLimits_Distinguishes2025vs2026Bounds()
    {
        var salary = 20_000m;
        var nationalId = "29001011234567";

        // 2025 period (Max cap is 14,500 EGP)
        var result2025 = _calculator.Calculate(
            salary,
            salary,
            isSubjectToInsurance: true,
            new DateOnly(2025, 11, 1),
            new DateOnly(2025, 11, 30),
            Array.Empty<CompensationComponent>(),
            nationalId
        );

        Assert.Equal(14_500.00m, result2025.InsurableWage);
        Assert.Equal(1_595.00m, result2025.EmployeeSocialInsurance); // 11% of 14,500

        // 2026 period (Max cap is 16,700 EGP)
        var result2026 = _calculator.Calculate(
            salary,
            salary,
            isSubjectToInsurance: true,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31),
            Array.Empty<CompensationComponent>(),
            nationalId
        );

        Assert.Equal(16_700.00m, result2026.InsurableWage);
        Assert.Equal(1_837.00m, result2026.EmployeeSocialInsurance); // 11% of 16,700
    }

    [Fact]
    public void Calculate_UnderMinimumSalary_ClampsToStatutoryMinimumInsurableWage()
    {
        var salary = 1_500m; // Under 2026 minimum of 2,700
        var nationalId = "29501011234567";

        var result = _calculator.Calculate(
            salary,
            salary,
            isSubjectToInsurance: true,
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 2, 28),
            Array.Empty<CompensationComponent>(),
            nationalId
        );

        Assert.Equal(2_700.00m, result.InsurableWage);
        Assert.Equal(297.00m, result.EmployeeSocialInsurance); // 11% of 2,700
    }

    [Fact]
    public void Calculate_MissingNationalId_FlagsRequiresReview()
    {
        var gross = 12_000m;

        var result = _calculator.Calculate(
            gross,
            gross,
            isSubjectToInsurance: true,
            new DateOnly(2026, 3, 1),
            new DateOnly(2026, 3, 31),
            Array.Empty<CompensationComponent>(),
            nationalId: null
        ); // Missing National ID

        Assert.True(result.RequiresReview);
        Assert.NotNull(result.ReviewNotes);
        Assert.Contains("National ID", result.ReviewNotes);
    }

    [Fact]
    public void Calculate_AuthorizedRecordedDeductions_AreSubtractedFromNet()
    {
        var gross = 15_000m;
        var nationalId = "29010151234567";

        var approvedDeduction = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            Title = "Club Membership Fee",
            Amount = 500m,
            Category = CompensationComponentCategory.Deduction,
            Status = CompensationComponentStatus.Active,
        };

        var draftDeduction = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            Title = "Unapproved Penalty",
            Amount = 1000m,
            Category = CompensationComponentCategory.Deduction,
            Status = CompensationComponentStatus.Inactive, // Inactive should not be deducted
        };

        var result = _calculator.Calculate(
            gross,
            gross,
            isSubjectToInsurance: true,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 30),
            new[] { approvedDeduction, draftDeduction },
            nationalId
        );

        Assert.Equal(500m, result.TotalAuthorizedDeductions);
        Assert.Contains(
            result.StatutoryLines,
            l => l.LineType == PayrollLineType.AuthorizedDeduction && l.Amount == 500m
        );
        Assert.DoesNotContain(result.StatutoryLines, l => l.Amount == 1000m);
    }

    [Fact]
    public void Calculate_EmployerInsurance_NeverDeductedFromNetPay()
    {
        var gross = 10_000m;
        var nationalId = "29010151234567";

        var result = _calculator.Calculate(
            gross,
            gross,
            isSubjectToInsurance: true,
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 31),
            Array.Empty<CompensationComponent>(),
            nationalId
        );

        // Employer share is 1,875.00
        Assert.Equal(1_875.00m, result.EmployerSocialInsurance);

        // Net must NOT have deducted 1,875.00
        // Net = 10,000 - 1,100 (Emp Ins) - 592.50 (Tax) - 5 (Martyrs) = 8,302.50
        Assert.Equal(8_302.50m, result.NetPayable);
        Assert.Equal(gross - result.TotalEmployeeStatutoryWithholdings, result.NetPayable);
    }

    [Theory]
    [InlineData(10_000.75, 86_800.00)] // 10,000.75 * 12 = 120,009 - 13,200 - 20,000 = 86,809 -> rounds down to 86,800
    [InlineData(10_000.40, 86_800.00)] // 10,000.40 * 12 = 120,004.80 - 13,200 - 20,000 = 86,804.80 -> rounds down to 86,800
    [InlineData(10_001.00, 86_810.00)] // 10,001.00 * 12 = 120,012 - 13,200 - 20,000 = 86,812 -> rounds down to 86,810
    public void Calculate_StatutoryArticle8Rounding_RoundsNetTaxableIncomeDownToNearestLower10EGP(
        decimal gross,
        decimal expectedTaxable
    )
    {
        var result = _calculator.Calculate(
            gross,
            baseSalary: 10_000m,
            isSubjectToInsurance: true,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            Array.Empty<CompensationComponent>(),
            nationalId: "29010151234567"
        );

        Assert.Equal(expectedTaxable, result.AnnualTaxableIncome);
        Assert.True(
            result.AnnualTaxableIncome % 10m == 0m,
            "Taxable income must be a multiple of 10 EGP per Article 8."
        );
    }

    [Fact]
    public void Calculate_NonTaxableAllowances_ExcludedFromIncomeTaxBase()
    {
        var baseSalary = 10_000m;
        var nonTaxableTransport = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            Title = "Official Travel Allowance",
            Amount = 2_000m,
            Category = CompensationComponentCategory.Allowance,
            Status = CompensationComponentStatus.Active,
            IsTaxable = false, // Statutory tax exemption
            IsSubjectToSocialInsurance = false,
            EffectiveFrom = new DateOnly(2026, 1, 1),
        };

        var gross = baseSalary + nonTaxableTransport.Amount; // 12,000 gross

        var result = _calculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            new[] { nonTaxableTransport },
            nationalId: "29010151234567"
        );

        // Taxable monthly gross is 10,000 (12,000 - 2,000 non-taxable allowance)
        // Annual taxable: 120,000 - 13,200 - 20,000 = 86,800
        Assert.Equal(86_800.00m, result.AnnualTaxableIncome);
        Assert.Equal(592.50m, result.MonthlyIncomeTax);
    }

    [Fact]
    public void Calculate_InsurableWage_IncludesActiveRemunerationComponentsSubjectToInsurance()
    {
        var baseSalary = 8_000m;
        var insurableRepresentation = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            Title = "Representation Allowance",
            Amount = 2_000m,
            Category = CompensationComponentCategory.Allowance,
            Status = CompensationComponentStatus.Active,
            IsTaxable = true,
            IsSubjectToSocialInsurance = true, // Statutory insurance inclusion
            EffectiveFrom = new DateOnly(2026, 1, 1),
        };

        var gross = 10_000m;

        var result = _calculator.Calculate(
            gross,
            baseSalary,
            isSubjectToInsurance: true,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            new[] { insurableRepresentation },
            nationalId: "29010151234567"
        );

        // Insurable Wage is baseSalary (8,000) + allowance (2,000) = 10,000 EGP
        Assert.Equal(10_000.00m, result.InsurableWage);
        Assert.Equal(1_100.00m, result.EmployeeSocialInsurance); // 11% of 10,000
        Assert.Equal(1_875.00m, result.EmployerSocialInsurance); // 18.75% of 10,000
    }

    [Theory]
    [InlineData(WageBasis.Daily, 0.00)]
    [InlineData(WageBasis.Hourly, 0.00)]
    [InlineData(WageBasis.Monthly, 5.00)]
    public void Calculate_MartyrsFund_ExemptsDailyAndHourlyIrregularWorkers(
        WageBasis wageBasis,
        decimal expectedMartyrsFund
    )
    {
        var gross = 10_000m;
        var result = _calculator.Calculate(
            gross,
            baseSalary: 10_000m,
            isSubjectToInsurance: true,
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 31),
            Array.Empty<CompensationComponent>(),
            nationalId: "29010151234567",
            wageBasis: wageBasis
        );

        Assert.Equal(expectedMartyrsFund, result.MartyrsFund);
    }

    [Theory]
    // Threshold 1: 600,000 EGP Transition
    [InlineData(600_000.00, 124_750.00, 10_395.83)]
    [InlineData(600_010.00, 128_752.50, 10_729.38)]
    // Threshold 2: 700,000 EGP Transition
    [InlineData(700_000.00, 153_750.00, 12_812.50)]
    [InlineData(700_010.00, 156_502.50, 13_041.88)]
    // Threshold 3: 800,000 EGP Transition
    [InlineData(800_000.00, 181_500.00, 15_125.00)]
    [InlineData(800_010.00, 185_002.50, 15_416.88)]
    // Threshold 4: 900,000 EGP Transition
    [InlineData(900_000.00, 210_000.00, 17_500.00)]
    [InlineData(900_010.00, 215_002.50, 17_916.88)]
    // Threshold 5: 1,200,000 EGP Transition
    [InlineData(1_200_000.00, 290_000.00, 24_166.67)]
    [InlineData(1_200_010.00, 300_002.75, 25_000.23)]
    public void Calculate_HighEarnerTransitionThresholds_MatchesOfficialGoldenVectors(
        decimal annualTaxableIncome,
        decimal expectedAnnualTax,
        decimal expectedMonthlyTax
    )
    {
        // Use reflection to verify private CalculateAnnualTax method directly
        var method = typeof(EgyptianStatutoryCalculator).GetMethod(
            "CalculateAnnualTax",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
        );

        Assert.NotNull(method);
        var annualTax = (decimal)method.Invoke(null, new object[] { annualTaxableIncome })!;
        var monthlyTax = Math.Round(annualTax / 12m, 2, MidpointRounding.AwayFromZero);

        Assert.Equal(expectedAnnualTax, annualTax);
        Assert.Equal(expectedMonthlyTax, monthlyTax);
    }
}
