using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat Invoice projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class InvoiceMapModel
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public string? SubscriptionId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public DateTime? PaidAt { get; set; }
    public string BillingCycle { get; set; } = string.Empty;
    public string? StripeInvoiceId { get; set; }
    public string? PdfUrl { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<InvoiceLineItemResponse> LineItems { get; set; } = [];
    public IReadOnlyList<PaymentTransactionResponse> Transactions { get; set; } = [];
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Invoice"/> details.
/// </summary>
public sealed class InvoiceMapDto
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public string? SubscriptionId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityDecimal))]
    public decimal SubTotal { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityDecimal))]
    public decimal DiscountAmount { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityDecimal))]
    public decimal TaxAmount { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityDecimal))]
    public decimal Total { get; set; }

    public string Status { get; set; } = string.Empty;

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityNullableDateTime))]
    public DateTime? DueDate { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityNullableDateTime))]
    public DateTime? PaidAt { get; set; }

    public string BillingCycle { get; set; } = string.Empty;
    public string? StripeInvoiceId { get; set; }
    public string? PdfUrl { get; set; }
    public string? Notes { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityLineItems))]
    public IReadOnlyList<InvoiceLineItemResponse> LineItems { get; set; } = [];

    [AstraValueConverter(typeof(InvoiceMaps), nameof(InvoiceMaps.IdentityTransactions))]
    public IReadOnlyList<PaymentTransactionResponse> Transactions { get; set; } = [];
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Invoice"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class InvoiceMaps
{
    /// <summary>
    /// Maps an <see cref="InvoiceMapModel"/> to an <see cref="InvoiceMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial InvoiceMapDto ToDto(this InvoiceMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for <see cref="decimal"/>.
    /// </summary>
    public static decimal IdentityDecimal(decimal value) => value;

    /// <summary>
    /// Identity converter for invoice line item lists.
    /// </summary>
    public static IReadOnlyList<InvoiceLineItemResponse> IdentityLineItems(
        IReadOnlyList<InvoiceLineItemResponse> value
    ) => value;

    /// <summary>
    /// Identity converter for payment transaction lists.
    /// </summary>
    public static IReadOnlyList<PaymentTransactionResponse> IdentityTransactions(
        IReadOnlyList<PaymentTransactionResponse> value
    ) => value;

    /// <summary>
    /// Converts a domain <see cref="Invoice"/> entity into a flat <see cref="InvoiceMapModel"/>.
    /// </summary>
    public static InvoiceMapModel ToModel(
        this Invoice entity,
        SecureIdMapper ids,
        IMapper mapper
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(mapper);

        return new InvoiceMapModel
        {
            Id = ids.Encrypt(entity.Id),
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = string.Empty,
            SubscriptionId = ids.Encrypt(entity.SubscriptionId),
            InvoiceNumber = entity.InvoiceNumber,
            Currency = entity.Currency.ToString(),
            SubTotal = entity.SubTotal,
            DiscountAmount = entity.DiscountAmount,
            TaxAmount = entity.TaxAmount,
            Total = entity.Total,
            Status = entity.Status.ToString(),
            DueDate = entity.DueDate,
            PaidAt = entity.PaidAt,
            BillingCycle = entity.BillingCycle.ToString(),
            StripeInvoiceId = entity.StripeInvoiceId,
            PdfUrl = entity.PdfUrl,
            Notes = entity.Notes,
            CreatedAt = entity.CreatedAt,
            LineItems = mapper.Map<List<InvoiceLineItemResponse>>(entity.LineItems),
            Transactions = mapper.Map<List<PaymentTransactionResponse>>(entity.Transactions),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Invoice"/> entity to <see cref="InvoiceResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static InvoiceResponse ToResponse(
        this Invoice entity,
        SecureIdMapper ids,
        IMapper mapper
    )
    {
        var dto = entity.ToModel(ids, mapper).ToDto();
        return new InvoiceResponse(
            dto.Id,
            dto.TenantId,
            dto.TenantName,
            dto.SubscriptionId,
            dto.InvoiceNumber,
            dto.Currency,
            dto.SubTotal,
            dto.DiscountAmount,
            dto.TaxAmount,
            dto.Total,
            dto.Status,
            dto.DueDate,
            dto.PaidAt,
            dto.BillingCycle,
            dto.StripeInvoiceId,
            dto.PdfUrl,
            dto.Notes,
            dto.CreatedAt,
            dto.LineItems,
            dto.Transactions
        );
    }
}
