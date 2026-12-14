using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Abstractions;

/// <summary>Finance uniqueness boundaries that have explicit conflict or replay behavior.</summary>
public enum FinanceUniqueConstraint
{
    AccountingAccountCode,
    AccountingTreeScope,
    AccountingPeriodCode,
    AccountingPeriodFiscalNumber,
    JournalEntryNumber,
    ExpenseCategoryCode,
    ExpenseNumber,
    CustomerInvoiceNumber,
    CustomerInvoiceReservation,
    CustomerInvoiceSourceReference,
    RecordedPaymentIdempotencyKey,
    PaymentAllocationIdempotencyKey,
    PaymentReceiptIdempotencyKey,
    PaymentRefundIdempotencyKey,
}

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that Finance module handlers strictly commit transactions to the FinanceDbContext.
/// </summary>
public interface IFinanceUnitOfWork : IUnitOfWork
{
    /// <summary>Checks whether this Finance consumer durably handled the event.</summary>
    Task<bool> HasConsumedEventAsync(
        Guid eventId,
        string consumerName,
        CancellationToken ct = default
    );

    /// <summary>
    /// Tracks the consumer receipt in the Finance context. The receipt is committed atomically
    /// with the handler's business changes by the next SaveChanges call.
    /// </summary>
    void RecordConsumedEvent(Guid eventId, string consumerName);

    /// <summary>Returns true only when the named Finance uniqueness boundary was violated.</summary>
    bool IsUniqueConstraintViolation(
        DbUpdateException exception,
        FinanceUniqueConstraint constraint
    );

    /// <summary>
    /// Detaches pending entities after a failed save so a replay result cannot leave stale
    /// financial mutations available to a later save in the same scoped context.
    /// </summary>
    void DiscardTrackedChangesAfterFailedSave();
}
