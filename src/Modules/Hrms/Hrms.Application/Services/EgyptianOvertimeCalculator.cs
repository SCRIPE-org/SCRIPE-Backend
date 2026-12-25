using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Statutory overtime multiplier and pay calculator aligned with Egyptian Labor Law No. 12/2003
/// (Art. 85) &amp; Law 14/2025: Daytime 1.35x, Nighttime 1.70x, Weekly Rest Day 2.00x, Public Holiday 2.00x.
/// </summary>
public static class EgyptianOvertimeCalculator
{
    public const decimal StandardDailyHours = 8m;
    public const decimal StandardMonthDays = 30m;

    public static decimal ResolveMultiplier(EgyptianOvertimeCategory category) =>
        category switch
        {
            EgyptianOvertimeCategory.Daytime => 1.35m,
            EgyptianOvertimeCategory.Nighttime => 1.70m,
            EgyptianOvertimeCategory.WeeklyRestDay => 2.00m,
            EgyptianOvertimeCategory.PublicHoliday => 2.00m,
            _ => 1.50m,
        };

    public static decimal ResolveHourlyEquivalent(WageBasis wageBasis, decimal baseRate) =>
        wageBasis switch
        {
            WageBasis.Monthly => baseRate / StandardMonthDays / StandardDailyHours,
            WageBasis.Daily => baseRate / StandardDailyHours,
            WageBasis.Hourly => baseRate,
            _ => baseRate / StandardMonthDays / StandardDailyHours,
        };

    public static decimal CalculatePay(
        WageBasis wageBasis,
        decimal baseRate,
        int approvedMinutes,
        EgyptianOvertimeCategory category
    )
    {
        if (approvedMinutes <= 0 || baseRate <= 0m) return 0m;
        var hours = approvedMinutes / 60m;
        var hourlyRate = ResolveHourlyEquivalent(wageBasis, baseRate);
        var multiplier = ResolveMultiplier(category);
        return Math.Round(hours * hourlyRate * multiplier, 2, MidpointRounding.AwayFromZero);
    }

    public static string GetDisplayLabel(EgyptianOvertimeCategory category) =>
        category switch
        {
            EgyptianOvertimeCategory.Daytime => "Daytime (1.35x)",
            EgyptianOvertimeCategory.Nighttime => "Nighttime (1.70x)",
            EgyptianOvertimeCategory.WeeklyRestDay => "Weekly Rest Day (2.00x)",
            EgyptianOvertimeCategory.PublicHoliday => "Public Holiday (2.00x)",
            _ => "Legacy Policy",
        };
}
