namespace Hrms.Domain.Enums;

/// <summary>
/// Operational category of an employee compensation component.
/// </summary>
public enum CompensationComponentCategory
{
    /// <summary>Regular or fixed supplementary allowance (housing, transport, mobile, etc.).</summary>
    Allowance = 1,

    /// <summary>Discretionary or performance bonus.</summary>
    Bonus = 2,

    /// <summary>Sales, production, or KPI-driven commission.</summary>
    Commission = 3,

    /// <summary>Explicit administrative deduction (advance recovery, equipment, loan repayment).</summary>
    Deduction = 4,
}
