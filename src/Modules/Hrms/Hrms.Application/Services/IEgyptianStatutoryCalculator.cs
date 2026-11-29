using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Breakdown of Egyptian statutory deductions, withholdings, and employer liabilities for an employee.
/// </summary>
public record EgyptianStatutoryResult(
    decimal InsurableWage,
    decimal EmployeeSocialInsurance,
    decimal EmployerSocialInsurance,
    decimal AnnualTaxableIncome,
    decimal MonthlyIncomeTax,
    decimal MartyrsFund,
    decimal TotalEmployeeStatutoryWithholdings,
    decimal TotalAuthorizedDeductions,
    decimal NetPayable,
    IReadOnlyList<PayrollLineItem> StatutoryLines,
    bool RequiresReview,
    string? ReviewNotes
);

/// <summary>
/// Detailed breakdown of Egyptian statutory deductions calculated using the official
/// cumulative year-to-date withholding methodology (Egyptian Income Tax Law 91/2005 & ETA directives).
/// </summary>
public record EgyptianCumulativeStatutoryResult(
    decimal InsurableWage,
    decimal EmployeeSocialInsurance,
    decimal EmployerSocialInsurance,
    decimal PeriodTaxableEarnings,
    decimal CumulativeTaxableEarnings,
    decimal AnnualizedTaxableBase,
    decimal AnnualTaxableIncome,
    decimal AnnualTaxLiability,
    decimal CumulativeTaxLiability,
    decimal PreviouslyAssessedTax,
    decimal MonthlyIncomeTax,
    decimal MartyrsFund,
    decimal TotalEmployeeStatutoryWithholdings,
    decimal TotalAuthorizedDeductions,
    decimal NetPayable,
    IReadOnlyList<PayrollLineItem> StatutoryLines,
    bool RequiresReview,
    string? ReviewNotes
);

/// <summary>
/// Authoritative calculation engine for Egyptian social insurance, wage taxes, and statutory funds.
/// </summary>
public interface IEgyptianStatutoryCalculator
{
    /// <summary>
    /// Computes date-effective statutory withholdings and employer liabilities according to official Egyptian legislation.
    /// </summary>
    EgyptianStatutoryResult Calculate(
        decimal grossEarnings,
        decimal baseSalary,
        bool isSubjectToInsurance,
        DateOnly periodStartDate,
        DateOnly periodEndDate,
        IReadOnlyCollection<CompensationComponent> components,
        string? nationalId,
        WageBasis wageBasis = WageBasis.Monthly
    );

    /// <summary>
    /// Computes date-effective statutory withholdings using the official Egyptian Tax Authority (ETA)
    /// cumulative year-to-date methodology across multiple consecutive payroll periods.
    /// </summary>
    EgyptianCumulativeStatutoryResult CalculateCumulative(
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
    );
}
