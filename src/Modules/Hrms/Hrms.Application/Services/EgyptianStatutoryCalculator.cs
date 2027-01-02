using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Authoritative calculation implementation for Egyptian payroll tax, social insurance, and statutory funds.
/// Supports both single-period annualization and official Egyptian Tax Authority (ETA) cumulative year-to-date calculation.
/// </summary>
public class EgyptianStatutoryCalculator : IEgyptianStatutoryCalculator
{
    private const decimal EmployeeSocialInsuranceRate = 0.11m;
    private const decimal EmployerSocialInsuranceRate = 0.1875m;
    private const decimal AnnualPersonalExemption = 20_000m; // Law No. 7 of 2024 / Law 151 of 2026
    private const decimal MartyrsFundRate = 0.0005m; // Law No. 16 of 2018 / Law No. 4 of 2021 (0.05%)

    public EgyptianStatutoryResult Calculate(
        decimal grossEarnings,
        decimal baseSalary,
        bool isSubjectToInsurance,
        DateOnly periodStartDate,
        DateOnly periodEndDate,
        IReadOnlyCollection<CompensationComponent> components,
        string? nationalId,
        WageBasis wageBasis = WageBasis.Monthly
    )
    {
        var cum = CalculateCumulative(
            grossEarnings,
            baseSalary,
            isSubjectToInsurance,
            periodStartDate,
            periodEndDate,
            components,
            nationalId,
            elapsedMonthsInTaxYear: 1,
            priorTaxableEarningsYtd: 0m,
            priorTaxWithheldYtd: 0m,
            wageBasis: wageBasis
        );

        return new EgyptianStatutoryResult(
            InsurableWage: cum.InsurableWage,
            EmployeeSocialInsurance: cum.EmployeeSocialInsurance,
            EmployerSocialInsurance: cum.EmployerSocialInsurance,
            AnnualTaxableIncome: cum.AnnualTaxableIncome,
            MonthlyIncomeTax: cum.MonthlyIncomeTax,
            MartyrsFund: cum.MartyrsFund,
            TotalEmployeeStatutoryWithholdings: cum.TotalEmployeeStatutoryWithholdings,
            TotalAuthorizedDeductions: cum.TotalAuthorizedDeductions,
            NetPayable: cum.NetPayable,
            StatutoryLines: cum.StatutoryLines,
            RequiresReview: cum.RequiresReview,
            ReviewNotes: cum.ReviewNotes
        );
    }

    public EgyptianCumulativeStatutoryResult CalculateCumulative(
        decimal grossEarnings,
        decimal baseSalary,
        bool isSubjectToInsurance,
        DateOnly periodStartDate,
        DateOnly periodEndDate,
        IReadOnlyCollection<CompensationComponent> components,
        string? nationalId,
        int elapsedMonthsInTaxYear,
        decimal priorTaxableEarningsYtd,
        decimal priorTaxWithheldYtd,
        WageBasis wageBasis = WageBasis.Monthly
    )
    {
        var statutoryLines = new List<PayrollLineItem>();
        var reviewReasons = new List<string>();

        int m = Math.Max(1, elapsedMonthsInTaxYear);

        // 1. Social Insurance Wage Limits (2025 vs 2026 Date-Effective Bounds)
        var (minCap, maxCap) = periodStartDate.Year >= 2026 ? (2_700m, 16_700m) : (2_300m, 14_500m);

        decimal insurableWage = 0m;
        decimal employeeSocialInsurance = 0m;
        decimal employerSocialInsurance = 0m;

        if (isSubjectToInsurance)
        {
            if (string.IsNullOrWhiteSpace(nationalId))
            {
                reviewReasons.Add("Employee subject to insurance lacks verified National ID.");
            }

            // Insurable wage is composed of base rate plus active components subject to social insurance (Law 148/2019)
            var activeInsurableComponents = components
                .Where(c =>
                    c.Category != CompensationComponentCategory.Deduction
                    && c.IsSubjectToSocialInsurance
                    && IsComponentActiveInPeriod(c, periodStartDate, periodEndDate)
                )
                .Sum(c => c.Amount);

            var rawInsurableWage = baseSalary + activeInsurableComponents;

            if (rawInsurableWage <= 0)
            {
                reviewReasons.Add("Missing base wage rate for insurable wage determination.");
                insurableWage = 0m;
                employeeSocialInsurance = 0m;
                employerSocialInsurance = 0m;
                statutoryLines.Add(
                    new PayrollLineItem
                    {
                        LineType = PayrollLineType.EmployeeSocialInsurance,
                        Description = "Social Insurance (Pending Base Salary)",
                        Amount = 0m,
                        CalculationDetails =
                            "Not charged: missing active compensation or contract base salary.",
                        IsPendingReview = true,
                    }
                );
            }
            else
            {
                insurableWage = Math.Clamp(rawInsurableWage, minCap, maxCap);
                employeeSocialInsurance = Math.Round(
                    insurableWage * EmployeeSocialInsuranceRate,
                    2,
                    MidpointRounding.AwayFromZero
                );
                employerSocialInsurance = Math.Round(
                    insurableWage * EmployerSocialInsuranceRate,
                    2,
                    MidpointRounding.AwayFromZero
                );

                statutoryLines.Add(
                    new PayrollLineItem
                    {
                        LineType = PayrollLineType.EmployeeSocialInsurance,
                        Description = $"Employee Social Insurance (11% of {insurableWage:N2} EGP)",
                        Amount = employeeSocialInsurance,
                        CalculationDetails = $"NOSI Law 148/2019 (Cap: {minCap:N0}-{maxCap:N0} EGP)",
                    }
                );

                statutoryLines.Add(
                    new PayrollLineItem
                    {
                        LineType = PayrollLineType.EmployerSocialInsurance,
                        Description = $"Employer Social Insurance (18.75% of {insurableWage:N2} EGP)",
                        Amount = employerSocialInsurance,
                        CalculationDetails = "Employer-only liability; not deducted from employee pay",
                    }
                );
            }
        }
        else
        {
            statutoryLines.Add(
                new PayrollLineItem
                {
                    LineType = PayrollLineType.EmployeeSocialInsurance,
                    Description = "Social Insurance (Exempt / Not Subject)",
                    Amount = 0m,
                    CalculationDetails = "Documented statutory insurance exemption",
                }
            );
        }

        // 2. Wage & Salary Income Tax (Official Egyptian Tax Authority Cumulative Methodology)
        // Non-taxable allowances are excluded from the taxable earnings base
        var nonTaxableEarnings = components
            .Where(c =>
                c.Category != CompensationComponentCategory.Deduction
                && !c.IsTaxable
                && IsComponentActiveInPeriod(c, periodStartDate, periodEndDate)
            )
            .Sum(c => c.Amount);

        var periodTaxableGross = Math.Max(0m, grossEarnings - nonTaxableEarnings);
        var periodTaxableEarnings = Math.Max(0m, periodTaxableGross - employeeSocialInsurance);

        // Cumulative Taxable Earnings to date
        var cumulativeTaxableEarnings = priorTaxableEarningsYtd + periodTaxableEarnings;

        // Annualized Taxable Base = (Cumulative Taxable / m) * 12
        var annualizedTaxableBase = (cumulativeTaxableEarnings / m) * 12m;
        var rawAnnualTaxableIncome = Math.Max(0m, annualizedTaxableBase - AnnualPersonalExemption);

        // Law 91/2005 Article 8 statutory mandate: Round down to nearest lower 10 EGP
        var annualTaxableIncome = Math.Floor(rawAnnualTaxableIncome / 10m) * 10m;

        // Calculate total annual tax liability
        var annualTaxLiability = CalculateAnnualTax(annualTaxableIncome);

        // Cumulative Tax Liability for m elapsed months
        var cumulativeTaxLiability = Math.Round(
            annualTaxLiability * (m / 12m),
            2,
            MidpointRounding.AwayFromZero
        );

        // Current period tax = Cumulative Tax Liability - Previously Assessed Tax
        var monthlyIncomeTax = Math.Max(
            0m,
            Math.Round(
                cumulativeTaxLiability - priorTaxWithheldYtd,
                2,
                MidpointRounding.AwayFromZero
            )
        );

        statutoryLines.Add(
            new PayrollLineItem
            {
                LineType = PayrollLineType.IncomeTaxWithholding,
                Description =
                    $"Salary Income Tax Withholding (Period {m}/12: {monthlyIncomeTax:N2} EGP)",
                Amount = monthlyIncomeTax,
                CalculationDetails =
                    $"ETA Cumulative Method: Annualized {annualTaxableIncome:N2} EGP, Cum. Liability {cumulativeTaxLiability:N2} EGP, Prior Withheld {priorTaxWithheldYtd:N2} EGP (Law 91/2005 Art. 8 & 13)",
            }
        );

        // 3. Martyrs & Victims Fund (Law 16/2018 amended by Law 4/2021: 0.05% of gross earnings)
        // Daily and hourly irregular workers are statutorily excluded
        decimal martyrsFund = 0m;
        if (wageBasis != WageBasis.Daily && wageBasis != WageBasis.Hourly)
        {
            martyrsFund = Math.Round(
                grossEarnings * MartyrsFundRate,
                2,
                MidpointRounding.AwayFromZero
            );
            if (martyrsFund > 0)
            {
                statutoryLines.Add(
                    new PayrollLineItem
                    {
                        LineType = PayrollLineType.MartyrsFund,
                        Description = "Martyrs & Victims Fund Contribution (0.05%)",
                        Amount = martyrsFund,
                        CalculationDetails = "Law No. 16 of 2018 amended by Law No. 4 of 2021",
                    }
                );
            }
        }
        else
        {
            statutoryLines.Add(
                new PayrollLineItem
                {
                    LineType = PayrollLineType.MartyrsFund,
                    Description = "Martyrs & Victims Fund (Statutory Exemption)",
                    Amount = 0m,
                    CalculationDetails = $"Statutorily exempt irregular worker ({wageBasis})",
                }
            );
        }

        // 4. Other Authorized Recorded Deductions (Phase 05 Approved Deductions)
        decimal totalAuthorizedDeductions = 0m;
        var approvedDeductions = components
            .Where(c =>
                c.Category == CompensationComponentCategory.Deduction
                && IsComponentActiveInPeriod(c, periodStartDate, periodEndDate)
            )
            .ToList();

        foreach (var deduction in approvedDeductions)
        {
            totalAuthorizedDeductions += deduction.Amount;
            statutoryLines.Add(
                new PayrollLineItem
                {
                    LineType = PayrollLineType.AuthorizedDeduction,
                    Description = deduction.Title,
                    Amount = deduction.Amount,
                    SourceEntityId = deduction.Id,
                    CalculationDetails = "Approved employer/employee deduction",
                }
            );
        }

        // 5. Total Employee Withholdings & Net Payable Reconciliation
        var totalEmployeeStatutoryWithholdings =
            employeeSocialInsurance + monthlyIncomeTax + martyrsFund;
        var netPayable =
            grossEarnings - totalEmployeeStatutoryWithholdings - totalAuthorizedDeductions;

        if (netPayable < 0)
        {
            reviewReasons.Add(
                $"Deductions and statutory withholdings ({totalEmployeeStatutoryWithholdings + totalAuthorizedDeductions:N2} EGP) exceed gross earnings ({grossEarnings:N2} EGP)."
            );
            netPayable = 0m;
        }

        var requiresReview = reviewReasons.Count > 0;
        var reviewNotes = requiresReview ? string.Join("; ", reviewReasons) : null;

        return new EgyptianCumulativeStatutoryResult(
            InsurableWage: insurableWage,
            EmployeeSocialInsurance: employeeSocialInsurance,
            EmployerSocialInsurance: employerSocialInsurance,
            PeriodTaxableEarnings: periodTaxableEarnings,
            CumulativeTaxableEarnings: cumulativeTaxableEarnings,
            AnnualizedTaxableBase: annualizedTaxableBase,
            AnnualTaxableIncome: annualTaxableIncome,
            AnnualTaxLiability: annualTaxLiability,
            CumulativeTaxLiability: cumulativeTaxLiability,
            PreviouslyAssessedTax: priorTaxWithheldYtd,
            MonthlyIncomeTax: monthlyIncomeTax,
            MartyrsFund: martyrsFund,
            TotalEmployeeStatutoryWithholdings: totalEmployeeStatutoryWithholdings,
            TotalAuthorizedDeductions: totalAuthorizedDeductions,
            NetPayable: netPayable,
            StatutoryLines: statutoryLines,
            RequiresReview: requiresReview,
            ReviewNotes: reviewNotes
        );
    }

    /// <summary>
    /// Calculates annual tax liability using Egypt progressive tax brackets and high-earner sliding threshold rules.
    /// </summary>
    private static decimal CalculateAnnualTax(decimal annualTaxableIncome)
    {
        if (annualTaxableIncome <= 0)
            return 0m;

        decimal totalTax = 0m;

        // Tier A: Normal Progression (Annual Net Taxable Income <= 600,000 EGP)
        if (annualTaxableIncome <= 600_000m)
        {
            // Bracket 1: 0 to 40,000 (0%)
            if (annualTaxableIncome <= 40_000m)
                return 0m;

            // Bracket 2: 40,001 to 55,000 (10%, max 1,500)
            var slice2 = Math.Min(annualTaxableIncome - 40_000m, 15_000m);
            totalTax += slice2 * 0.10m;
            if (annualTaxableIncome <= 55_000m)
                return totalTax;

            // Bracket 3: 55,001 to 70,000 (15%, max 2,250)
            var slice3 = Math.Min(annualTaxableIncome - 55_000m, 15_000m);
            totalTax += slice3 * 0.15m;
            if (annualTaxableIncome <= 70_000m)
                return totalTax;

            // Bracket 4: 70,001 to 200,000 (20%, max 26,000)
            var slice4 = Math.Min(annualTaxableIncome - 70_000m, 130_000m);
            totalTax += slice4 * 0.20m;
            if (annualTaxableIncome <= 200_000m)
                return totalTax;

            // Bracket 5: 200,001 to 400,000 (22.5%, max 45,000)
            var slice5 = Math.Min(annualTaxableIncome - 200_000m, 200_000m);
            totalTax += slice5 * 0.225m;
            if (annualTaxableIncome <= 400_000m)
                return totalTax;

            // Bracket 6: 400,001 to 600,000 (25%)
            var slice6 = annualTaxableIncome - 400_000m;
            totalTax += slice6 * 0.25m;
            return totalTax;
        }

        // Tier B: High Earners (> 600,000 to 700,000 EGP) — Bracket 1 (0%) eliminated, starts at 10% on first 55,000
        if (annualTaxableIncome <= 700_000m)
        {
            var slice = Math.Min(annualTaxableIncome, 55_000m);
            totalTax += slice * 0.10m;

            if (annualTaxableIncome > 55_000m)
            {
                var s3 = Math.Min(annualTaxableIncome - 55_000m, 15_000m);
                totalTax += s3 * 0.15m;
            }
            if (annualTaxableIncome > 70_000m)
            {
                var s4 = Math.Min(annualTaxableIncome - 70_000m, 130_000m);
                totalTax += s4 * 0.20m;
            }
            if (annualTaxableIncome > 200_000m)
            {
                var s5 = Math.Min(annualTaxableIncome - 200_000m, 200_000m);
                totalTax += s5 * 0.225m;
            }
            if (annualTaxableIncome > 400_000m)
            {
                var s6 = annualTaxableIncome - 400_000m;
                totalTax += s6 * 0.25m;
            }
            return totalTax;
        }

        // Tier C: High Earners (> 700,000 to 800,000 EGP) — Brackets 1 & 2 eliminated, starts at 15% on first 70,000
        if (annualTaxableIncome <= 800_000m)
        {
            var slice = Math.Min(annualTaxableIncome, 70_000m);
            totalTax += slice * 0.15m;

            if (annualTaxableIncome > 70_000m)
            {
                var s4 = Math.Min(annualTaxableIncome - 70_000m, 130_000m);
                totalTax += s4 * 0.20m;
            }
            if (annualTaxableIncome > 200_000m)
            {
                var s5 = Math.Min(annualTaxableIncome - 200_000m, 200_000m);
                totalTax += s5 * 0.225m;
            }
            if (annualTaxableIncome > 400_000m)
            {
                var s6 = annualTaxableIncome - 400_000m;
                totalTax += s6 * 0.25m;
            }
            return totalTax;
        }

        // Tier D: High Earners (> 800,000 to 900,000 EGP) — Brackets 1, 2, 3 eliminated, starts at 20% on first 200,000
        if (annualTaxableIncome <= 900_000m)
        {
            var slice = Math.Min(annualTaxableIncome, 200_000m);
            totalTax += slice * 0.20m;

            if (annualTaxableIncome > 200_000m)
            {
                var s5 = Math.Min(annualTaxableIncome - 200_000m, 200_000m);
                totalTax += s5 * 0.225m;
            }
            if (annualTaxableIncome > 400_000m)
            {
                var s6 = annualTaxableIncome - 400_000m;
                totalTax += s6 * 0.25m;
            }
            return totalTax;
        }

        // Tier E: High Earners (> 900,000 to 1,200,000 EGP) — Brackets 1, 2, 3, 4 eliminated, starts at 22.5% on first 400,000
        if (annualTaxableIncome <= 1_200_000m)
        {
            var slice = Math.Min(annualTaxableIncome, 400_000m);
            totalTax += slice * 0.225m;

            if (annualTaxableIncome > 400_000m)
            {
                var s6 = annualTaxableIncome - 400_000m;
                totalTax += s6 * 0.25m;
            }
            return totalTax;
        }

        // Tier F: Super Earners (> 1,200,000 EGP) — Brackets 1, 2, 3, 4, 5 eliminated, starts at 25% on first 1,200,000 + 27.5% on excess
        var sBase = Math.Min(annualTaxableIncome, 1_200_000m);
        totalTax += sBase * 0.25m;

        if (annualTaxableIncome > 1_200_000m)
        {
            var sTop = annualTaxableIncome - 1_200_000m;
            totalTax += sTop * 0.275m;
        }

        return totalTax;
    }

    private static bool IsComponentActiveInPeriod(
        CompensationComponent component,
        DateOnly periodStart,
        DateOnly periodEnd
    )
    {
        if (component.Status != CompensationComponentStatus.Active)
        {
            return false;
        }

        if (component.Frequency == CompensationComponentFrequency.OneTime)
        {
            return component.EffectiveFrom >= periodStart && component.EffectiveFrom <= periodEnd;
        }

        return component.EffectiveFrom <= periodEnd
            && (!component.EffectiveTo.HasValue || component.EffectiveTo.Value >= periodStart);
    }
}
