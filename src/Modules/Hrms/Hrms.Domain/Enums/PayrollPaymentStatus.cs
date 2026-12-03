namespace Hrms.Domain.Enums;

/// <summary>
/// Payment reporting and reconciliation lifecycle status for a payroll run.
/// Stamped factually as Unverified/Reported until confirmed by financial clearance.
/// </summary>
public enum PayrollPaymentStatus
{
    NotReported = 0,
    PaymentReported = 1,
    Reconciled = 2,
}
