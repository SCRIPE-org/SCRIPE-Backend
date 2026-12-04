namespace Hrms.Application.Services;

public sealed record AnnualLeaveCalculationInput(
    DateOnly HireDate,
    DateOnly? DateOfBirth,
    int LeaveYear,
    int PriorServiceYears = 0,
    bool HasVerifiedDisability = false,
    bool IsHazardousLocation = false,
    decimal? CompanyPolicyDaysOverride = null
);

public sealed record AnnualLeaveCalculationResult(
    decimal EntitledDays,
    string RuleApplied,
    bool RequiresReview,
    string? ReviewReason,
    decimal StatutoryDays
);

public interface IEgyptAnnualLeaveCalculator
{
    AnnualLeaveCalculationResult Calculate(AnnualLeaveCalculationInput input);
}
