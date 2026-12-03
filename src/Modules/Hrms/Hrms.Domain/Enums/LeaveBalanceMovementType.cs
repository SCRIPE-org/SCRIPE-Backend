namespace Hrms.Domain.Enums;

/// <summary>
/// Type of mutation recorded in the append-only leave balance ledger.
/// </summary>
public enum LeaveBalanceMovementType
{
    OpeningBalance = 1,
    StatutoryAccrual = 2,
    ManualAdjustment = 3,
    LeaveDebit = 4,
    LeaveReversal = 5,
    Carryover = 6,
    Settlement = 7,
}
