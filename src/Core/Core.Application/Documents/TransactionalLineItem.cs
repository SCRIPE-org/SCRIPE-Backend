namespace Core.Application.Documents;

/// <summary>
/// Individual line item on an invoice, payment receipt, payslip, or account statement.
/// </summary>
public sealed record TransactionalLineItem(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string? SkuOrCode = null,
    string? UnitLabel = null,
    decimal? DiscountAmount = null,
    decimal? TaxRatePercent = null,
    decimal? TaxAmount = null,
    bool IsDeduction = false
);
