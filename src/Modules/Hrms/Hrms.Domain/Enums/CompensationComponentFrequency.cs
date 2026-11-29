namespace Hrms.Domain.Enums;

/// <summary>
/// Recurrence pattern for a compensation component.
/// </summary>
public enum CompensationComponentFrequency
{
    /// <summary>Repeats every pay period/month during the active interval.</summary>
    MonthlyRecurring = 1,

    /// <summary>Single-occurrence payment or deduction effective on the designated date/period.</summary>
    OneTime = 2
}

