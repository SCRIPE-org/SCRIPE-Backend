using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

public sealed record EndOfServiceCalculationInput(
    DateOnly HireDate,
    DateOnly TerminationDate,
    EndOfServiceReason Reason,
    decimal LastMonthlySalary,
    decimal UnusedLeaveDays,
    decimal UnpaidWagesAmount,
    decimal OutstandingAdvanceDeduction,
    decimal UnappliedPenaltyDeduction,
    decimal OtherAdjustments
);

public sealed record EndOfServiceCalculationResult(
    decimal ServiceYears,
    decimal GratuityAmount,
    decimal LeaveEncashmentAmount,
    decimal NetSettlementAmount,
    string CalculationNotes,
    string LegalDisclaimer
);

/// <summary>
/// Calculates Egyptian End-of-Service settlement estimates following standard contract/severance
/// rules (0.5 month/year first 5 years, 1.0 month/year thereafter, resignation scaling) plus
/// unused annual leave encashment and outstanding deductions.
/// </summary>
public static class EgyptianEndOfServiceCalculator
{
    public const string StandardDisclaimer =
        "Advisory calculation following Egyptian Labor Law No. 12/2003 & Law 14/2025 conventions "
        + "(0.5 mo/yr first 5 yrs, 1.0 mo/yr thereafter; resignation scaling <2y=0, 2-5y=1/3, 5-10y=2/3, >=10y=100%). "
        + "Verify final figures against the employee's contract, court guidance, and authorized HR/Legal counsel before disbursement.";

    public static EndOfServiceCalculationResult Calculate(EndOfServiceCalculationInput input)
    {
        var days = Math.Max(0, input.TerminationDate.DayNumber - input.HireDate.DayNumber);
        var serviceYears = Math.Round(days / 365.25m, 4, MidpointRounding.AwayFromZero);

        var firstFiveYears = Math.Min(serviceYears, 5m);
        var beyondFiveYears = Math.Max(0m, serviceYears - 5m);
        var baseGratuity = (firstFiveYears * 0.5m * input.LastMonthlySalary)
            + (beyondFiveYears * 1.0m * input.LastMonthlySalary);

        decimal scalingFactor = 1.0m;
        string scalingNote = "Full gratuity (100%)";
        if (input.Reason == EndOfServiceReason.Resignation)
        {
            if (serviceYears < 2m)
            {
                scalingFactor = 0m;
                scalingNote = "Resignation under 2 years (0%)";
            }
            else if (serviceYears < 5m)
            {
                scalingFactor = 1m / 3m;
                scalingNote = "Resignation 2–5 years (1/3)";
            }
            else if (serviceYears < 10m)
            {
                scalingFactor = 2m / 3m;
                scalingNote = "Resignation 5–10 years (2/3)";
            }
            else
            {
                scalingFactor = 1m;
                scalingNote = "Resignation 10+ years (100%)";
            }
        }

        var gratuityAmount = Math.Round(baseGratuity * scalingFactor, 2, MidpointRounding.AwayFromZero);
        var dailyRate = input.LastMonthlySalary / 30m;
        var leaveEncashment = Math.Round(
            Math.Max(0m, input.UnusedLeaveDays) * dailyRate,
            2,
            MidpointRounding.AwayFromZero
        );

        var net = Math.Round(
            gratuityAmount
                + leaveEncashment
                + input.UnpaidWagesAmount
                + input.OtherAdjustments
                - input.OutstandingAdvanceDeduction
                - input.UnappliedPenaltyDeduction,
            2,
            MidpointRounding.AwayFromZero
        );

        var notes =
            $"Service: {serviceYears:0.00} yrs | Base gratuity: {baseGratuity:N2} EGP | {scalingNote} => {gratuityAmount:N2} EGP | "
            + $"Leave encashment: {input.UnusedLeaveDays:0.##} days @ {dailyRate:N2}/day = {leaveEncashment:N2} EGP.";

        return new EndOfServiceCalculationResult(
            ServiceYears: Math.Round(serviceYears, 2, MidpointRounding.AwayFromZero),
            GratuityAmount: gratuityAmount,
            LeaveEncashmentAmount: leaveEncashment,
            NetSettlementAmount: net,
            CalculationNotes: notes,
            LegalDisclaimer: StandardDisclaimer
        );
    }
}
