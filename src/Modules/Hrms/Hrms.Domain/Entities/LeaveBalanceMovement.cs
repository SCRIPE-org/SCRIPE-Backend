using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Append-only movement ledger tracking all mutations to an employee's annual leave balance.
/// Guarantees full audit provenance, idempotency, and balance integrity.
/// </summary>
public class LeaveBalanceMovement : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid LeaveBalanceId { get; set; }
    public Guid StaffMemberId { get; set; }

    public LeaveBalanceMovementType MovementType { get; set; }

    /// <summary>
    /// Quantity of days credited (positive) or debited (negative).
    /// </summary>
    public decimal AmountDays { get; set; }

    /// <summary>
    /// Calculated remaining balance immediately after this movement.
    /// </summary>
    public decimal BalanceAfter { get; set; }

    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// Optional reference to the initiating aggregate (e.g. LeaveRequestId).
    /// </summary>
    public Guid? ReferenceId { get; set; }

    /// <summary>
    /// Idempotency key supplied by the client/command to prevent duplicate credits/debits.
    /// </summary>
    public string? IdempotencyKey { get; set; }
}
