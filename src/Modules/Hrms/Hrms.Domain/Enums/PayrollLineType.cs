namespace Hrms.Domain.Enums;

/// <summary>
/// Classification of individual earnings or deduction lines in an employee payroll calculation.
/// </summary>
public enum PayrollLineType
{
    BaseWage = 1,
    Allowance = 2,
    Bonus = 3,
    Commission = 4,
    Overtime = 5,
    DeductionCandidate = 6,
    Adjustment = 7,
    EmployeeSocialInsurance = 8,
    EmployerSocialInsurance = 9,
    IncomeTaxWithholding = 10,
    MartyrsFund = 11,
    AuthorizedDeduction = 12,
}
