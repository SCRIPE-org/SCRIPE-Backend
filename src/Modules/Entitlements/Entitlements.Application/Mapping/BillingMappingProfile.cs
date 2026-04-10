using AutoMapper;
using Core.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AutoMapper profile for billing entities (Invoice, InvoiceLineItem, PaymentTransaction).
/// </summary>
public class BillingMappingProfile : Profile
{
    private readonly IIdEncryptionService _idEncryption;

    public BillingMappingProfile(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;

        // ── Invoice → InvoiceResponse ──
        CreateMap<Invoice, InvoiceResponse>()
            .ForCtorParam("Id", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.Id)))
            .ForCtorParam("TenantId", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.TenantId)))
            .ForCtorParam("SubscriptionId", opt => opt.MapFrom(src =>
                src.SubscriptionId.HasValue ? _idEncryption.Encrypt(src.SubscriptionId.Value) : null))
            .ForCtorParam("Currency", opt => opt.MapFrom(src => src.Currency.ToString()))
            .ForCtorParam("Status", opt => opt.MapFrom(src => src.Status.ToString()))
            .ForCtorParam("BillingCycle", opt => opt.MapFrom(src => src.BillingCycle.ToString()));

        // ── Invoice → InvoiceListResponse ──
        CreateMap<Invoice, InvoiceListResponse>()
            .ForCtorParam("Id", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.Id)))
            .ForCtorParam("TenantId", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.TenantId)))
            .ForCtorParam("Currency", opt => opt.MapFrom(src => src.Currency.ToString()))
            .ForCtorParam("Status", opt => opt.MapFrom(src => src.Status.ToString()))
            .ForCtorParam("BillingCycle", opt => opt.MapFrom(src => src.BillingCycle.ToString()));

        // ── InvoiceLineItem → InvoiceLineItemResponse ──
        CreateMap<InvoiceLineItem, InvoiceLineItemResponse>()
            .ForCtorParam("Id", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.Id)));

        // ── PaymentTransaction → PaymentTransactionResponse ──
        CreateMap<PaymentTransaction, PaymentTransactionResponse>()
            .ForCtorParam("Id", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.Id)))
            .ForCtorParam("InvoiceId", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.InvoiceId)))
            .ForCtorParam("TenantId", opt => opt.MapFrom(src => _idEncryption.Encrypt(src.TenantId)))
            .ForCtorParam("Gateway", opt => opt.MapFrom(src => src.Gateway.ToString()))
            .ForCtorParam("Currency", opt => opt.MapFrom(src => src.Currency.ToString()))
            .ForCtorParam("Status", opt => opt.MapFrom(src => src.Status.ToString()));
    }
}
