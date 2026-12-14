using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Finance.Application.Abstractions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Finance.Infrastructure.Persistence;

/// <summary>
/// Finance-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap FinanceDbContext.
/// </summary>
public sealed class FinanceUnitOfWork : UnitOfWork, IFinanceUnitOfWork
{
    private readonly FinanceDbContext _context;

    public FinanceUnitOfWork(FinanceDbContext context)
        : base(context)
    {
        _context = context;
    }

    public Task<bool> HasConsumedEventAsync(
        Guid eventId,
        string consumerName,
        CancellationToken ct = default
    ) =>
        _context
            .InboxMessages.AsNoTracking()
            .AnyAsync(
                message => message.EventId == eventId && message.HandlerName == consumerName,
                ct
            );

    public void RecordConsumedEvent(Guid eventId, string consumerName) =>
        _context.InboxMessages.Add(
            new InboxMessage
            {
                EventId = eventId,
                HandlerName = consumerName,
                ProcessedOn = DateTime.UtcNow,
            }
        );

    /// <inheritdoc />
    public void DiscardTrackedChangesAfterFailedSave()
    {
        _context.ChangeTracker.Clear();
    }

    public bool IsUniqueConstraintViolation(
        DbUpdateException exception,
        FinanceUniqueConstraint constraint
    )
    {
        ArgumentNullException.ThrowIfNull(exception);
        var expectedNames = GetProviderConstraintNames(constraint);

        for (
            var current = exception.InnerException;
            current is not null;
            current = current.InnerException
        )
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState == PostgresErrorCodes.UniqueViolation
                    && expectedNames.Contains(
                        postgres.ConstraintName,
                        StringComparer.OrdinalIgnoreCase
                    );
            }

            if (current is SqlException sqlServer)
            {
                return sqlServer.Number is 2601 or 2627
                    && ContainsExpectedConstraint(sqlServer.Message, expectedNames);
            }

            if (current is OracleException oracle)
            {
                return oracle.Number == 1
                    && ContainsExpectedConstraint(oracle.Message, expectedNames);
            }
        }

        return false;
    }

    private static string[] GetProviderConstraintNames(FinanceUniqueConstraint constraint) =>
        constraint switch
        {
            FinanceUniqueConstraint.AccountingAccountCode => ["UX_FIN_ACCT_SCOPE_CODE"],
            FinanceUniqueConstraint.AccountingTreeScope => ["UX_FIN_ACCT_TREE_SCOPE"],
            FinanceUniqueConstraint.AccountingPeriodCode => ["UX_FIN_PERIOD_SCOPE_CODE"],
            FinanceUniqueConstraint.AccountingPeriodFiscalNumber => ["UX_FIN_PERIOD_FISCAL_NUM"],
            FinanceUniqueConstraint.JournalEntryNumber => ["UX_FIN_JE_SCOPE_NUM"],
            FinanceUniqueConstraint.ExpenseCategoryCode => ["UX_FIN_EXPCAT_SCOPE_CODE"],
            FinanceUniqueConstraint.ExpenseNumber => ["UX_FIN_EXP_SCOPE_NUM"],
            FinanceUniqueConstraint.CustomerInvoiceNumber =>
            [
                "IX_customer_invoices_tenant_id_invoice_number",
                "IX_CustomerInvoices_TenantId_InvoiceNumber",
                "IX_CUSTOMER_INVOICES_TENANT_ID_INVOICE_NUMBER",
            ],
            FinanceUniqueConstraint.CustomerInvoiceReservation =>
            [
                "IX_customer_invoices_tenant_id_reservation_id",
                "IX_CustomerInvoices_TenantId_ReservationId",
                "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
            ],
            FinanceUniqueConstraint.CustomerInvoiceSourceReference =>
            [
                "IX_customer_invoices_tenant_id_source_reference",
                "IX_CustomerInvoices_TenantId_SourceReference",
                "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_REFERENCE",
            ],
            FinanceUniqueConstraint.RecordedPaymentIdempotencyKey =>
            [
                "IX_recorded_payments_tenant_id_idempotency_key",
                "IX_RecordedPayments_TenantId_IdempotencyKey",
                "IX_RECORDED_PAYMENTS_TENANT_ID_IDEMPOTENCY_KEY",
            ],
            FinanceUniqueConstraint.PaymentAllocationIdempotencyKey =>
            [
                "IX_payment_allocations_tenant_id_idempotency_key",
                "IX_PaymentAllocations_TenantId_IdempotencyKey",
                "IX_PAYMENT_ALLOCATIONS_TENANT_ID_IDEMPOTENCY_KEY",
            ],
            FinanceUniqueConstraint.PaymentReceiptIdempotencyKey =>
            [
                "IX_payment_receipts_tenant_id_idempotency_key",
                "IX_PaymentReceipts_TenantId_IdempotencyKey",
                "IX_PAYMENT_RECEIPTS_TENANT_ID_IDEMPOTENCY_KEY",
            ],
            FinanceUniqueConstraint.PaymentRefundIdempotencyKey =>
            [
                "IX_payment_refunds_tenant_id_idempotency_key",
                "IX_PaymentRefunds_TenantId_IdempotencyKey",
                "IX_PAYMENT_REFUNDS_TENANT_ID_IDEMPOTENCY_KEY",
            ],
            _ => throw new ArgumentOutOfRangeException(
                nameof(constraint),
                constraint,
                "Unknown Finance uniqueness boundary."
            ),
        };

    private static bool ContainsExpectedConstraint(
        string providerMessage,
        IReadOnlyCollection<string> expectedNames
    ) =>
        expectedNames.Any(name =>
            providerMessage.Contains(name, StringComparison.OrdinalIgnoreCase)
        );
}
