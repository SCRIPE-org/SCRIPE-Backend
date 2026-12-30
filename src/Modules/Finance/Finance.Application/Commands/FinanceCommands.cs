using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Commands;

/// <summary>
/// Represents the IssueCustomerInvoiceCommand type.
/// </summary>
public sealed record IssueCustomerInvoiceCommand(
    string CustomerContactId,
    string PayerContactId,
    string? ReservationId,
    string? PriceSnapshotId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    string CurrencyCode,
    DateTime? DueAtUtc,
    string? Source,
    string? SourceReference,
    IReadOnlyList<FinanceInvoiceLineInput> Lines,
    string? IdempotencyKey = null,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinanceInvoices:"];
}

/// <summary>
/// Represents the RecordExternalPaymentCommand type.
/// </summary>
public sealed record RecordExternalPaymentCommand(
    string PayerContactId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    string IdempotencyKey,
    string? ExternalReference,
    string? Reason,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
) : ICommand<RecordedPaymentResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public RecordExternalPaymentCommand(
        string payerContactId,
        string? reservationId,
        string? schedulableResourceId,
        string? facilityResourceProfileId,
        PaymentMethod method,
        string currencyCode,
        decimal amount,
        string? externalReference,
        string? reason
    )
        : this(
            payerContactId,
            reservationId,
            schedulableResourceId,
            facilityResourceProfileId,
            method,
            currencyCode,
            amount,
            string.Empty,
            externalReference,
            reason
        ) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}

/// <summary>
/// Represents the AllocatePaymentCommand type.
/// </summary>
public sealed record AllocatePaymentCommand(
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey = "",
    IReadOnlyList<PaymentLineAttributionInput>? LineAllocations = null
) : ICommand<PaymentAllocationResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}

/// <summary>
/// Represents the IssuePaymentReceiptCommand type.
/// </summary>
public sealed record IssuePaymentReceiptCommand(
    string PaymentId,
    string IdempotencyKey,
    string? Notes
) : ICommand<PaymentReceiptResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public IssuePaymentReceiptCommand(string paymentId, string? notes)
        : this(paymentId, string.Empty, notes) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:"];
}

/// <summary>
/// Represents the RefundPaymentCommand type.
/// </summary>
public sealed record RefundPaymentCommand(
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey,
    string Reason,
    string? ExternalReference,
    IReadOnlyList<PaymentLineAttributionInput>? LineRefunds = null
) : ICommand<PaymentRefundResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public RefundPaymentCommand(
        string paymentId,
        string invoiceId,
        decimal amount,
        string reason,
        string? externalReference
    )
        : this(paymentId, invoiceId, amount, string.Empty, reason, externalReference, null) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["FinancePayments:", "FinanceInvoices:"];
}
