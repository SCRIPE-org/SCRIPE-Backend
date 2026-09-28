
using AstraFlow.Mapper.Conventions;
using Core.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AstraFlow v1.6.0 convention mapping profile for the Entitlements module.
///
/// <para>
/// Handles simple Entitlements entity → DTO mappings with the fluent convention API.
/// Complex mappings with nested children (Edition→EditionResponse with prices + features,
/// Invoice→InvoiceResponse with line items + transactions) remain in
/// <see cref="EntitlementsMappingRule"/> as explicit rules.
/// </para>
///
/// <para>
/// IDs are encrypted via <see cref="IIdEncryptionService"/> passed at construction
/// time. The profile is instantiated by <c>AddCoreApplication</c> via a late-binding
/// service resolution pattern that avoids any mid-registration DI anti-patterns.
/// </para>
///
/// <para>
/// Pairs registered here:
/// <list type="bullet">
///   <item>Feature → FeatureResponse</item>
///   <item>Feature → FeatureListResponse</item>
///   <item>EditionFeature → EditionFeatureDto</item>
///   <item>InvoiceLineItem → InvoiceLineItemResponse</item>
///   <item>PaymentTransaction → PaymentTransactionResponse</item>
/// </list>
/// </para>
/// </summary>
public sealed class EntitlementsConventionProfile : ConventionMappingProfile
{
    public EntitlementsConventionProfile(IIdEncryptionService idEncryption)
    {
        // ── Feature → FeatureResponse ────────────────────────────────────────────
        CreateMap<Feature, FeatureResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.Name, m => m.Required())
            .ForMember(d => d.DisplayNameEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DisplayNameAr, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Category, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.SortOrder, m => m.Required())
            .ForMember(d => d.IsVisibleInUI, m => m.Required())
            .ForMember(d => d.ValueType, m => m.MapFrom(s => s.ValueType.ToString()))
            .ForMember(d => d.DefaultValue, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Module, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Description, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.IsMarketingOnly, m => m.Required())
            .ForMember(d => d.CreatedAt, m => m.Required())
            .ForMember(d => d.ModifiedAt, m => m.MapFrom(s => s.ModifiedAt));

        // ── Feature → FeatureListResponse ───────────────────────────────────────
        CreateMap<Feature, FeatureListResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.Name, m => m.Required())
            .ForMember(d => d.DisplayNameEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DisplayNameAr, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Category, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.SortOrder, m => m.Required())
            .ForMember(d => d.IsVisibleInUI, m => m.Required())
            .ForMember(d => d.ValueType, m => m.MapFrom(s => s.ValueType.ToString()))
            .ForMember(d => d.DefaultValue, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Module, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.IsMarketingOnly, m => m.Required())
            .ForMember(d => d.CreatedAt, m => m.Required());

        // ── InvoiceLineItem → InvoiceLineItemResponse ────────────────────────────
        CreateMap<InvoiceLineItem, InvoiceLineItemResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.Description, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Quantity, m => m.Required())
            .ForMember(d => d.UnitPrice, m => m.Required())
            .ForMember(d => d.Total, m => m.Required());

        // ── PaymentTransaction → PaymentTransactionResponse ──────────────────────
        CreateMap<PaymentTransaction, PaymentTransactionResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id) ?? string.Empty))
            .ForMember(d => d.InvoiceId, m => m.ConvertUsing<Guid?>(s => s.InvoiceId, id => id.HasValue ? idEncryption.Encrypt(id.Value) ?? string.Empty : string.Empty))
            .ForMember(d => d.TenantId, m => m.ConvertUsing<Guid>(s => s.TenantId, id => idEncryption.Encrypt(id) ?? string.Empty))
            .ForMember(d => d.Gateway, m => m.MapFrom(s => s.Gateway.ToString()))
            .ForMember(d => d.GatewayTransactionId, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.GatewayCustomerId, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Amount, m => m.Required())
            .ForMember(d => d.Currency, m => m.MapFrom(s => s.Currency.ToString()))
            .ForMember(d => d.Status, m => m.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.FailureReason, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.ProcessedAt, m => m.MapFrom(s => s.ProcessedAt))
            .ForMember(d => d.RefundedAt, m => m.MapFrom(s => s.RefundedAt))
            .ForMember(d => d.CreatedAt, m => m.Required());

        // ── EditionFeature → EditionFeatureDto ──────────────────────────────────
        CreateMap<EditionFeature, EditionFeatureDto>()
            .ForMember(d => d.FeatureId, m => m.ConvertUsing<Guid>(s => s.FeatureId, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.FeatureName, m => m.MapFrom(s => s.Feature.Name))
            .ForMember(d => d.Value, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.ValueType, m => m.MapFrom(s => s.Feature.ValueType.ToString()))
            .ForMember(d => d.Category, m => m.MapFrom(s => s.Feature.Category))
            .ForMember(d => d.SortOrder, m => m.MapFrom(s => s.Feature.SortOrder))
            .ForMember(d => d.DisplayNameEn, m => m.MapFrom(s => s.Feature.DisplayNameEn))
            .ForMember(d => d.DisplayNameAr, m => m.MapFrom(s => s.Feature.DisplayNameAr))
            .ForMember(d => d.DisplayLabelEn, m => m.MapFrom(s => s.DisplayLabelEn))
            .ForMember(d => d.DisplayLabelAr, m => m.MapFrom(s => s.DisplayLabelAr))
            .ForMember(d => d.IsMarketingOnly, m => m.MapFrom(s => s.Feature.IsMarketingOnly))
            .ForMember(d => d.IsHighlight, m => m.MapFrom(s => s.IsHighlight))
            .ForMember(d => d.HighlightOrder, m => m.MapFrom(s => s.HighlightOrder));

        // ── EditionCategory → EditionCategoryResponse ──────────────────────────
        CreateMap<EditionCategory, EditionCategoryResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.Name, m => m.Required())
            .ForMember(d => d.DisplayNameEn, m => m.Required())
            .ForMember(d => d.DisplayNameAr, m => m.MapFrom(s => s.DisplayNameAr))
            .ForMember(d => d.Description, m => m.MapFrom(s => s.Description))
            .ForMember(d => d.SortOrder, m => m.Required())
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.CreatedAt, m => m.Required())
            .ForMember(d => d.ModifiedAt, m => m.MapFrom(s => s.ModifiedAt));

        // ── EditionCategory → EditionCategoryListResponse ──────────────────────
        CreateMap<EditionCategory, EditionCategoryListResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing<Guid>(s => s.Id, id => idEncryption.Encrypt(id)))
            .ForMember(d => d.Name, m => m.Required())
            .ForMember(d => d.DisplayNameEn, m => m.Required())
            .ForMember(d => d.DisplayNameAr, m => m.MapFrom(s => s.DisplayNameAr))
            .ForMember(d => d.SortOrder, m => m.Required())
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.CreatedAt, m => m.Required());
    }
}
