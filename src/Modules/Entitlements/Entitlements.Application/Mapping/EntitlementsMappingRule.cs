using Core.Application.Mapping;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

public sealed class EntitlementsMappingRule : IObjectMappingRule
{
    private readonly EncryptedIdMapper _ids;

    public EntitlementsMappingRule(EncryptedIdMapper ids)
    {
        _ids = ids;
    }

    public bool CanMap(Type sourceType, Type destinationType) =>
        sourceType == typeof(Feature) && destinationType == typeof(FeatureResponse) ||
        sourceType == typeof(Feature) && destinationType == typeof(FeatureListResponse) ||
        sourceType == typeof(EditionFeature) && destinationType == typeof(EditionFeatureDto) ||
        sourceType == typeof(Edition) && destinationType == typeof(EditionResponse) ||
        sourceType == typeof(Edition) && destinationType == typeof(EditionListResponse) ||
        sourceType == typeof(TenantSubscription) && destinationType == typeof(SubscriptionResponse) ||
        sourceType == typeof(TenantSubscription) && destinationType == typeof(SubscriptionListResponse) ||
        sourceType == typeof(TenantFeatureOverride) && destinationType == typeof(FeatureOverrideResponse) ||
        sourceType == typeof(Invoice) && destinationType == typeof(InvoiceResponse) ||
        sourceType == typeof(InvoiceLineItem) && destinationType == typeof(InvoiceLineItemResponse) ||
        sourceType == typeof(PaymentTransaction) && destinationType == typeof(PaymentTransactionResponse);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            Feature feature when destinationType == typeof(FeatureResponse) => ToFeature(feature),
            Feature feature when destinationType == typeof(FeatureListResponse) => ToFeatureList(feature),
            EditionFeature feature when destinationType == typeof(EditionFeatureDto) => ToEditionFeature(feature),
            Edition edition when destinationType == typeof(EditionResponse) => ToEdition(edition, mapper),
            Edition edition when destinationType == typeof(EditionListResponse) => ToEditionList(edition),
            TenantSubscription subscription when destinationType == typeof(SubscriptionResponse) => ToSubscription(subscription),
            TenantSubscription subscription when destinationType == typeof(SubscriptionListResponse) => ToSubscriptionList(subscription),
            TenantFeatureOverride over when destinationType == typeof(FeatureOverrideResponse) => ToOverride(over),
            Invoice invoice when destinationType == typeof(InvoiceResponse) => ToInvoice(invoice, mapper),
            InvoiceLineItem lineItem when destinationType == typeof(InvoiceLineItemResponse) => ToInvoiceLineItem(lineItem),
            PaymentTransaction tx when destinationType == typeof(PaymentTransactionResponse) => ToTransaction(tx),
            _ => throw new InvalidOperationException(
                $"No Entitlements mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'.")
        };
    }

    private FeatureResponse ToFeature(Feature src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.DisplayNameEn,
            src.DisplayNameAr,
            src.Category,
            src.SortOrder,
            src.IsVisibleInUI,
            src.ValueType.ToString(),
            src.DefaultValue,
            src.Module,
            src.Description,
            src.IsSystem,
            src.CreatedAt,
            src.ModifiedAt);

    private FeatureListResponse ToFeatureList(Feature src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.DisplayNameEn,
            src.DisplayNameAr,
            src.Category,
            src.SortOrder,
            src.IsVisibleInUI,
            src.ValueType.ToString(),
            src.DefaultValue,
            src.Module,
            src.IsSystem,
            src.CreatedAt);

    private EditionFeatureDto ToEditionFeature(EditionFeature src) =>
        new(
            _ids.Encrypt(src.FeatureId),
            src.Feature.Name,
            src.Value,
            src.Feature.ValueType.ToString(),
            src.Feature.Category,
            src.Feature.SortOrder,
            src.Feature.DisplayNameEn,
            src.Feature.DisplayNameAr);

    private EditionResponse ToEdition(Edition src, IMapper mapper) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.DisplayNameEn,
            src.DisplayNameAr,
            src.Description,
            src.Tagline,
            src.RecommendationLabels,
            src.IsSystem,
            src.IsRetired,
            _ids.Encrypt(src.CreatedByTenantId),
            _ids.Encrypt(src.FallbackEditionId),
            src.FallbackEdition != null ? src.FallbackEdition.Name : null,
            src.OverflowPolicy.ToString(),
            mapper.Map<List<EditionFeatureDto>>(src.Features.Where(ef => !ef.IsDeleted)),
            src.Prices != null
                ? src.Prices.Select(p => new EditionPriceResponse(
                    _ids.Encrypt(p.EditionId),
                    p.Currency.ToString(),
                    p.BillingCycle.ToString(),
                    p.Amount)).ToList()
                : new List<EditionPriceResponse>(),
            src.Prices != null
                ? src.Prices
                    .Where(p => p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly)
                    .Select(p => (decimal?)p.Amount)
                    .FirstOrDefault()
                : null,
            src.CreatedAt,
            src.ModifiedAt,
            src.AllowMonthly,
            src.AllowYearly,
            src.AllowLifetime,
            src.AllowTrial,
            src.TrialDurationDays,
            src.TrialIsFree,
            src.TrialDiscountPercent,
            src.GracePeriodDays,
            src.MaxActiveSubscriptions,
            src.TierLevel,
            src.IsSelfServiceEnabled,
            src.IsContactSalesOnly);

    private EditionListResponse ToEditionList(Edition src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.DisplayNameEn,
            src.DisplayNameAr,
            src.Tagline,
            src.RecommendationLabels,
            src.IsSystem,
            src.IsRetired,
            src.FallbackEdition != null ? src.FallbackEdition.Name : null,
            src.Features != null
                ? src.Features.Count(ef =>
                    !ef.IsDeleted &&
                    !string.IsNullOrWhiteSpace(ef.Value) &&
                    ef.Value != "false" &&
                    ef.Value != "0")
                : 0,
            src.CreatedAt,
            src.Prices != null
                ? src.Prices
                    .Where(p => p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly)
                    .Select(p => (decimal?)p.Amount)
                    .FirstOrDefault()
                : null,
            src.AllowMonthly,
            src.AllowYearly,
            src.AllowLifetime,
            src.AllowTrial,
            src.TierLevel,
            src.MaxActiveSubscriptions,
            src.IsSelfServiceEnabled,
            src.IsContactSalesOnly);

    private SubscriptionResponse ToSubscription(TenantSubscription src) =>
        new(
            _ids.Encrypt(src.Id),
            _ids.Encrypt(src.TenantId),
            _ids.Encrypt(src.EditionId),
            src.Edition?.Name ?? "[Deleted Edition]",
            src.Type.ToString(),
            src.Status.ToString(),
            src.StartDate,
            src.EndDate,
            src.TrialEndsAt,
            src.GracePeriodEndsAt,
            src.ExpiryBehavior.ToString(),
            src.Edition?.FallbackEdition != null ? src.Edition.FallbackEdition.Name : null,
            src.DowngradedFromEditionId.HasValue,
            src.DowngradedFromEdition?.Name,
            src.DowngradedFromType?.ToString(),
            src.DowngradedAt,
            src.CreatedAt,
            src.ModifiedAt,
            src.Currency.ToString(),
            src.BaseAmount,
            src.AdjustmentAmount,
            src.TotalAmount,
            src.TotalAmountUsd,
            src.ExchangeRateToUsd,
            src.AppliedPromotionName,
            src.PromotionDiscount,
            src.RefundType.ToString(),
            src.RefundAmount,
            src.RefundedAt,
            src.RefundReason,
            src.GatewayCustomerId,
            src.GatewaySubscriptionId);

    private SubscriptionListResponse ToSubscriptionList(TenantSubscription src) =>
        new(
            _ids.Encrypt(src.Id),
            _ids.Encrypt(src.TenantId),
            _ids.Encrypt(src.EditionId),
            src.Edition?.Name ?? "[Deleted Edition]",
            src.Type.ToString(),
            src.Status.ToString(),
            src.StartDate,
            src.EndDate,
            src.ExpiryBehavior.ToString(),
            src.Edition?.FallbackEdition != null ? src.Edition.FallbackEdition.Name : null,
            src.DowngradedFromEditionId.HasValue,
            src.DowngradedFromEdition?.Name,
            src.DowngradedFromType?.ToString(),
            src.DowngradedAt,
            src.CreatedAt,
            src.Currency.ToString(),
            src.BaseAmount,
            src.AdjustmentAmount,
            src.TotalAmount,
            src.TotalAmountUsd,
            src.ExchangeRateToUsd,
            src.AppliedPromotionName,
            src.PromotionDiscount,
            src.RefundType.ToString(),
            src.RefundAmount,
            src.RefundedAt,
            src.RefundReason,
            src.GatewayCustomerId,
            src.GatewaySubscriptionId);

    private FeatureOverrideResponse ToOverride(TenantFeatureOverride src) =>
        new(
            _ids.Encrypt(src.Id),
            _ids.Encrypt(src.TenantId),
            _ids.Encrypt(src.FeatureId),
            src.Feature != null ? src.Feature.Name : "Unknown",
            src.Value,
            src.Feature != null ? src.Feature.ValueType.ToString() : "String",
            src.Reason,
            src.CreatedAt,
            src.ModifiedAt,
            src.CostAdjustment != null && !src.CostAdjustment.IsDeleted
                ? src.CostAdjustment.AmountUsd
                : null,
            src.CostAdjustment != null && !src.CostAdjustment.IsDeleted
                ? src.CostAdjustment.Reason
                : null);

    private InvoiceResponse ToInvoice(Invoice src, IMapper mapper) =>
        new(
            _ids.Encrypt(src.Id),
            _ids.Encrypt(src.TenantId),
            string.Empty,
            _ids.Encrypt(src.SubscriptionId),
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
            mapper.Map<List<InvoiceLineItemResponse>>(src.LineItems),
            mapper.Map<List<PaymentTransactionResponse>>(src.Transactions));

    private InvoiceLineItemResponse ToInvoiceLineItem(InvoiceLineItem src) =>
        new(_ids.Encrypt(src.Id), src.Description, src.Quantity, src.UnitPrice, src.Total);

    private PaymentTransactionResponse ToTransaction(PaymentTransaction src) =>
        new(
            _ids.Encrypt(src.Id),
            _ids.Encrypt(src.InvoiceId),
            _ids.Encrypt(src.TenantId),
            src.Gateway.ToString(),
            src.GatewayTransactionId,
            src.GatewayCustomerId,
            src.Amount,
            src.Currency.ToString(),
            src.Status.ToString(),
            src.FailureReason,
            src.ProcessedAt,
            src.RefundedAt,
            src.CreatedAt);
}
