using Core.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Commands;

internal static class FinanceResponseMapper
{
    public static RecordedPaymentResponse ToPayment(
        RecordedPayment payment,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(payment.Id),
            payment.PaymentNumber,
            payment.Status,
            payment.Method,
            payment.CurrencyCode,
            payment.Amount,
            payment.AllocatedAmount,
            payment.UnallocatedAmount,
            ids.Encrypt(payment.PayerContactId),
            EncryptOptional(payment.ReservationId, ids),
            EncryptOptional(payment.SchedulableResourceId, ids),
            EncryptOptional(payment.FacilityResourceProfileId, ids),
            payment.RecordedAtUtc,
            payment.ExternalReference,
            payment.Reason,
            wasIdempotentReplay,
            PayerDisplayName: null,
            payment.ScopeLevel,
            EncryptOptional(payment.BranchId, ids),
            EncryptOptional(payment.SiteId, ids),
            EncryptOptional(payment.DepartmentId, ids),
            payment.SourceEntityTypeKey,
            EncryptOptional(payment.SourceEntityId, ids)
        );

    public static PaymentAllocationResponse ToAllocation(
        PaymentAllocation allocation,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false,
        IReadOnlyList<PaymentLineAttributionResponse>? lineAllocations = null
    ) =>
        new(
            ids.Encrypt(allocation.Id),
            ids.Encrypt(allocation.PaymentId),
            ids.Encrypt(allocation.InvoiceId),
            allocation.Amount,
            allocation.AllocatedAtUtc,
            wasIdempotentReplay,
            lineAllocations
        );

    public static PaymentReceiptResponse ToReceipt(
        PaymentReceipt receipt,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(receipt.Id),
            ids.Encrypt(receipt.RecordedPaymentId),
            receipt.ReceiptNumber,
            receipt.IssuedAtUtc,
            wasIdempotentReplay
        );

    public static PaymentRefundResponse ToRefund(
        PaymentRefund refund,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false,
        IReadOnlyList<PaymentLineAttributionResponse>? lineRefunds = null
    ) =>
        new(
            ids.Encrypt(refund.Id),
            ids.Encrypt(refund.RecordedPaymentId),
            ids.Encrypt(refund.CustomerInvoiceId),
            refund.CurrencyCode,
            refund.Amount,
            refund.Reason,
            refund.RefundedAtUtc,
            wasIdempotentReplay,
            lineRefunds
        );

    public static string? EncryptOptional(Guid? id, IIdEncryptionService ids) =>
        id.HasValue ? ids.Encrypt(id.Value) : null;
}
