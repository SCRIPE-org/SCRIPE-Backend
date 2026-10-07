using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Commands;

public sealed record IssueCustomerInvoiceCommand(
    string CustomerPartyId,
    string PayerPartyId,
    string? ReservationId,
    string? PriceSnapshotId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    string CurrencyCode,
    DateTime? DueAtUtc,
    string? Source,
    string? SourceReference,
    IReadOnlyList<FinanceInvoiceLineInput> Lines) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinanceInvoices:"];
}

public sealed record RecordExternalPaymentCommand(
    string PayerPartyId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    string IdempotencyKey,
    string? ExternalReference,
    string? Reason) : ICommand<RecordedPaymentResponse>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}

public sealed record AllocatePaymentCommand(
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey) : ICommand<PaymentAllocationResponse>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}

public sealed record IssuePaymentReceiptCommand(
    string PaymentId,
    string IdempotencyKey,
    string? Notes) : ICommand<PaymentReceiptResponse>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:"];
}

public sealed record RefundPaymentCommand(
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey,
    string Reason,
    string? ExternalReference) : ICommand<PaymentRefundResponse>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}
