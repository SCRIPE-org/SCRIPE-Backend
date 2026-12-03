namespace Hrms.Application.Services;

/// <summary>
/// Authoritative calculation service implementing Egypt-first statutory annual leave entitlement
/// according to Egyptian Labour Law 14/2025, Article 124, with company policy override protections.
/// </summary>
public sealed class EgyptAnnualLeaveCalculator : IEgyptAnnualLeaveCalculator
{
    public AnnualLeaveCalculationResult Calculate(AnnualLeaveCalculationInput input)
    {
        if (input.HireDate == default)
        {
            return new AnnualLeaveCalculationResult(
                EntitledDays: 0,
                RuleApplied: "Law14_2025_Art124_MissingHireDate",
                RequiresReview: true,
                ReviewReason: "Hire date is missing or invalid. Requires manual HR review.",
                StatutoryDays: 0
            );
        }

        var yearStart = new DateOnly(input.LeaveYear, 1, 1);
        var yearEnd = new DateOnly(input.LeaveYear, 12, 31);

        if (input.HireDate > yearEnd)
        {
            return new AnnualLeaveCalculationResult(
                EntitledDays: 0,
                RuleApplied: "Law14_2025_Art124_FutureHireDate",
                RequiresReview: true,
                ReviewReason: $"Staff member hire date ({input.HireDate:yyyy-MM-dd}) is after calculation year {input.LeaveYear}.",
                StatutoryDays: 0
            );
        }

        decimal statutoryDays;
        string ruleApplied;
        bool requiresReview = false;
        string? reviewReason = null;

        // 1. Disability & Dwarfism Tier (Art. 124 - 45 days)
        if (input.HasVerifiedDisability)
        {
            statutoryDays = 45m;
            ruleApplied = "Law14_2025_Art124_Disability45";
        }
        else
        {
            // Calculate employee age as of Jan 1 of the leave year
            int age = 0;
            if (input.DateOfBirth.HasValue && input.DateOfBirth.Value != default)
            {
                age = input.LeaveYear - input.DateOfBirth.Value.Year;
                if (
                    input.DateOfBirth.Value
                    > new DateOnly(
                        input.LeaveYear,
                        input.DateOfBirth.Value.Month,
                        input.DateOfBirth.Value.Day
                    )
                )
                {
                    age--;
                }
            }

            if (input.HireDate >= yearStart)
            {
                // Hired during the calculation year
                var effectiveMonthsInYear =
                    ((yearEnd.Year - input.HireDate.Year) * 12)
                    + (yearEnd.Month - input.HireDate.Month);
                if (yearEnd.Day >= input.HireDate.Day)
                {
                    effectiveMonthsInYear++;
                }

                int totalCreditedYears = Math.Max(0, input.PriorServiceYears);

                if (input.DateOfBirth.HasValue && age >= 50)
                {
                    statutoryDays = 30m;
                    ruleApplied = "Law14_2025_Art124_AgeFifty30";
                }
                else if (totalCreditedYears >= 10)
                {
                    statutoryDays = 30m;
                    ruleApplied = "Law14_2025_Art124_TenYearsService30";
                }
                else if (effectiveMonthsInYear >= 6)
                {
                    statutoryDays = 15m;
                    ruleApplied = "Law14_2025_Art124_SixMonthsToYear15";
                }
                else
                {
                    statutoryDays = 0m;
                    ruleApplied = "Law14_2025_Art124_UnderSixMonths0";
                    requiresReview = true;
                    reviewReason =
                        $"Continuous service during {input.LeaveYear} is {effectiveMonthsInYear} months (< 6 months statutory threshold under Law 14/2025 Art. 124).";
                }
            }
            else
            {
                // Hired prior to calculation year
                int monthsBeforeYearStart =
                    ((yearStart.Year - input.HireDate.Year) * 12)
                    + (yearStart.Month - input.HireDate.Month);
                if (input.HireDate.Day > 1)
                {
                    monthsBeforeYearStart--;
                }

                int completedServiceYears = monthsBeforeYearStart / 12;
                int totalCreditedYears =
                    completedServiceYears + Math.Max(0, input.PriorServiceYears);

                // 2. Age 50 or 10-Year Service Tier (Art. 124 - 30 days)
                if (input.DateOfBirth.HasValue && age >= 50)
                {
                    statutoryDays = 30m;
                    ruleApplied = "Law14_2025_Art124_AgeFifty30";
                }
                else if (totalCreditedYears >= 10)
                {
                    statutoryDays = 30m;
                    ruleApplied = "Law14_2025_Art124_TenYearsService30";
                }
                // 3. Second Year Through Ninth Year Tier (Art. 124 - 21 days)
                else if (totalCreditedYears >= 1 || monthsBeforeYearStart >= 12)
                {
                    statutoryDays = 21m;
                    ruleApplied = "Law14_2025_Art124_Standard21";
                }
                // 4. First Year of Service Tier (Art. 124 - 15 days for 6-12 months continuous service)
                else if (monthsBeforeYearStart >= 6)
                {
                    statutoryDays = 15m;
                    ruleApplied = "Law14_2025_Art124_SixMonthsToYear15";
                }
                else
                {
                    statutoryDays = 0m;
                    ruleApplied = "Law14_2025_Art124_UnderSixMonths0";
                    requiresReview = true;
                    reviewReason =
                        $"Continuous service as of start of {input.LeaveYear} is {monthsBeforeYearStart} months (< 6 months statutory threshold under Law 14/2025 Art. 124).";
                }
            }
        }

        // 5. Arduous / Remote / Hazardous Location (+7 days statutory add-on)
        if (input.IsHazardousLocation)
        {
            statutoryDays += 7m;
            ruleApplied += "_HazardousPlus7";
        }

        // 6. Company Policy Override vs Statutory Minimum Floor
        decimal finalDays = statutoryDays;
        if (input.CompanyPolicyDaysOverride.HasValue)
        {
            if (input.CompanyPolicyDaysOverride.Value >= statutoryDays)
            {
                finalDays = input.CompanyPolicyDaysOverride.Value;
                ruleApplied =
                    $"CompanyPolicyOverride: {input.CompanyPolicyDaysOverride.Value:0.##} days (Statutory: {statutoryDays:0.##})";
                requiresReview = false;
            }
            else
            {
                // Company policy cannot undercut statutory minimum floor
                finalDays = statutoryDays;
                ruleApplied +=
                    $" (Company override {input.CompanyPolicyDaysOverride.Value:0.##} days was below statutory floor {statutoryDays:0.##})";
                requiresReview = true;
                reviewReason =
                    $"Company policy override ({input.CompanyPolicyDaysOverride.Value:0.##} days) cannot undercut statutory minimum floor ({statutoryDays:0.##} days under Law 14/2025 Art. 124). Statutory floor applied.";
            }
        }

        return new AnnualLeaveCalculationResult(
            EntitledDays: finalDays,
            RuleApplied: ruleApplied,
            RequiresReview: requiresReview,
            ReviewReason: reviewReason,
            StatutoryDays: statutoryDays
        );
    }
}
