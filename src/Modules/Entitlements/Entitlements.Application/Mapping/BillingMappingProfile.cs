using AutoMapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AutoMapper profile for billing entities (Invoice, InvoiceLineItem, PaymentTransaction).
/// Uses the standard resolver pattern — parameterless constructor, DI-resolved resolvers.
/// </summary>
public class BillingMappingProfile : Profile
{
    public BillingMappingProfile()
    {
        // ── Invoice → InvoiceResponse ──
        CreateMap<Invoice, InvoiceResponse>()
            .ConstructUsing((src, ctx) => new InvoiceResponse(
                ctx.Mapper.Map<string>(src.Id),
                ctx.Mapper.Map<string>(src.TenantId),
                src.SubscriptionId.HasValue ? ctx.Mapper.Map<string>(src.SubscriptionId.Value) : null,
                src.InvoiceNumber,
                src.Currency.ToString(),
                src.SubTotal,
                src.DiscountAmount,
                src.TaxAmount,
                src.Total,
                src.Status.ToString(),
                src.DueDate,
                src.PaidAt,
                src.BillingCycle.ToString(),
                src.StripeInvoiceId,
                src.PdfUrl,
                src.Notes,
                src.CreatedAt,
                src.LineItems.Select(li => new InvoiceLineItemResponse(
                    ctx.Mapper.Map<string>(li.Id),
                    li.Description,
                    li.Quantity,
                    li.UnitPrice,
                    li.Total
                )).ToList(),
                src.Transactions.Select(t => new PaymentTransactionResponse(
                    ctx.Mapper.Map<string>(t.Id),
                    ctx.Mapper.Map<string>(t.InvoiceId),
                    ctx.Mapper.Map<string>(t.TenantId),
                    t.Gateway.ToString(),
                    t.GatewayTransactionId,
                    t.GatewayCustomerId,
                    t.Amount,
                    t.Currency.ToString(),
                    t.Status.ToString(),
                    t.FailureReason,
                    t.ProcessedAt,
                    t.RefundedAt,
                    t.CreatedAt
                )).ToList()
            ))
            .ForMember(d => d.Id, opt => opt.MapFrom<InvoiceIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<InvoiceTenantIdResolver>())
            .ForMember(d => d.SubscriptionId, opt => opt.MapFrom<InvoiceSubscriptionIdResolver>());

        // ── Invoice → InvoiceListResponse ──
        CreateMap<Invoice, InvoiceListResponse>()
            .ConstructUsing((src, ctx) => new InvoiceListResponse(
                ctx.Mapper.Map<string>(src.Id),
                ctx.Mapper.Map<string>(src.TenantId),
                src.InvoiceNumber,
                src.Currency.ToString(),
                src.Total,
                src.Status.ToString(),
                src.DueDate,
                src.PaidAt,
                src.BillingCycle.ToString(),
                src.CreatedAt
            ))
            .ForMember(d => d.Id, opt => opt.MapFrom<InvoiceIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<InvoiceTenantIdResolver>());

        // ── PaymentTransaction → PaymentTransactionResponse (standalone, for transactions list) ──
        CreateMap<PaymentTransaction, PaymentTransactionResponse>()
            .ConstructUsing((src, ctx) => new PaymentTransactionResponse(
                ctx.Mapper.Map<string>(src.Id),
                ctx.Mapper.Map<string>(src.InvoiceId),
                ctx.Mapper.Map<string>(src.TenantId),
                src.Gateway.ToString(),
                src.GatewayTransactionId,
                src.GatewayCustomerId,
                src.Amount,
                src.Currency.ToString(),
                src.Status.ToString(),
                src.FailureReason,
                src.ProcessedAt,
                src.RefundedAt,
                src.CreatedAt
            ))
            .ForMember(d => d.Id, opt => opt.MapFrom<TransactionIdResolver>())
            .ForMember(d => d.InvoiceId, opt => opt.MapFrom<TransactionInvoiceIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<TransactionTenantIdResolver>());

        // Guid → string (encrypted) — handled globally by core module.
    }
}
