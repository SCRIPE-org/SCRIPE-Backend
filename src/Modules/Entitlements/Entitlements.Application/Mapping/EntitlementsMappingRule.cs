// FILE-EXCEPTION: file length

using AstraFlow.Mapper;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Defines utility methods and parameters for the Entitlements Mapping Rule component within the identity, billing, or system layers.
/// </summary>
public sealed class EntitlementsMappingRule : IDeclaredObjectMappingRule
{
    /// <summary>
    /// Explicit mapping pairs handled by this rule.
    /// ONLY pairs with complex logic (nested children, computed fields, multi-enum conversions)
    /// live here.
    ///
    /// Simple flat pairs (Feature→FeatureResponse, InvoiceLineItem→InvoiceLineItemResponse,
    /// PaymentTransaction→PaymentTransactionResponse, EditionFeature→EditionFeatureDto) are
    /// served by <see cref="EntitlementsConventionProfile"/> via AstraFlow v1.6.0 convention
    /// mapping — registering them here would cause a duplicate-pair startup error.
    /// </summary>
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        // ── Complex: Edition→EditionResponse (nested prices + features list) ──
        ObjectMappingPair.Create<Edition, EditionResponse>(),
        ObjectMappingPair.Create<Edition, EditionListResponse>(),
        // ── Complex: TenantSubscription (multi-enum strings, nullable fk nav) ─
        ObjectMappingPair.Create<TenantSubscription, SubscriptionResponse>(),
        ObjectMappingPair.Create<TenantSubscription, SubscriptionListResponse>(),
        // ── Complex: FeatureOverrideResponse (computed cost adjustment fields) ─
        ObjectMappingPair.Create<TenantFeatureOverride, FeatureOverrideResponse>(),
        // ── Complex: Invoice→InvoiceResponse (nested line items + transactions)─
        ObjectMappingPair.Create<Invoice, InvoiceResponse>(),
        // NOTE: Feature→FeatureResponse, Feature→FeatureListResponse,
        // EditionFeature→EditionFeatureDto, InvoiceLineItem→InvoiceLineItemResponse,
        // PaymentTransaction→PaymentTransactionResponse have been MOVED to
        // EntitlementsConventionProfile.
    ];

    private readonly SecureIdMapper _ids;

    public EntitlementsMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            Edition edition when destinationType == typeof(EditionResponse) => ToEdition(
                edition,
                mapper
            ),
            Edition edition when destinationType == typeof(EditionListResponse) => ToEditionList(
                edition
            ),
            TenantSubscription subscription when destinationType == typeof(SubscriptionResponse) =>
                ToSubscription(subscription),
            TenantSubscription subscription
                when destinationType == typeof(SubscriptionListResponse) => ToSubscriptionList(
                subscription
            ),
            TenantFeatureOverride over when destinationType == typeof(FeatureOverrideResponse) =>
                ToOverride(over),
            Invoice invoice when destinationType == typeof(InvoiceResponse) => ToInvoice(
                invoice,
                mapper
            ),
            _ => throw new InvalidOperationException(
                $"No Entitlements mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'."
            ),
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
            src.IsMarketingOnly,
            src.CreatedAt,
            src.ModifiedAt
        );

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
            src.IsMarketingOnly,
            src.CreatedAt
        );

    private EditionFeatureDto ToEditionFeature(EditionFeature src) =>
        new(
            _ids.Encrypt(src.FeatureId),
            src.Feature.Name,
            src.Value,
            src.Feature.ValueType.ToString(),
            src.Feature.Category,
            src.Feature.SortOrder,
            src.Feature.DisplayNameEn,
            src.Feature.DisplayNameAr,
            src.DisplayLabelEn,
            src.DisplayLabelAr,
            src.Feature.IsMarketingOnly,
            src.IsHighlight,
            src.HighlightOrder
        );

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
                ? src
                    .Prices.Select(p => new EditionPriceResponse(
                        _ids.Encrypt(p.EditionId),
                        p.Currency.ToString(),
                        p.BillingCycle.ToString(),
                        p.Amount
                    ))
                    .ToList()
                : new List<EditionPriceResponse>(),
            src.Prices != null
                ? src
                    .Prices.Where(p =>
                        p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly
                    )
                    .Select(p => (decimal?)p.Amount)
                    .FirstOrDefault()
                : null,
            src.CreatedAt,
            src.ModifiedAt,
            _ids.Encrypt(src.EditionCategoryId),
            src.EditionCategory?.DisplayNameEn,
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
            src.IsContactSalesOnly,
            src.IsFree
        );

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
                    !ef.IsDeleted
                    && !string.IsNullOrWhiteSpace(ef.Value)
                    && ef.Value != "false"
                    && ef.Value != "0"
                )
                : 0,
            src.CreatedAt,
            src.Prices != null
                ? src
                    .Prices.Where(p =>
                        p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly
                    )
                    .Select(p => (decimal?)p.Amount)
                    .FirstOrDefault()
                : null,
            _ids.Encrypt(src.EditionCategoryId),
            src.EditionCategory?.DisplayNameEn,
            src.AllowMonthly,
            src.AllowYearly,
            src.AllowLifetime,
            src.AllowTrial,
            src.TierLevel,
            src.MaxActiveSubscriptions,
            src.IsSelfServiceEnabled,
            src.IsContactSalesOnly,
            src.IsFree
        );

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
            src.GatewaySubscriptionId
        );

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
            src.GatewaySubscriptionId
        );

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
                : null
        );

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
            mapper.Map<List<PaymentTransactionResponse>>(src.Transactions)
        );

    private InvoiceLineItemResponse ToInvoiceLineItem(InvoiceLineItem src) =>
        new(_ids.Encrypt(src.Id), src.Description, src.Quantity, src.UnitPrice, src.Total);

    private PaymentTransactionResponse ToTransaction(PaymentTransaction src) =>
        new(
            _ids.Encrypt(src.Id) ?? string.Empty,
            _ids.Encrypt(src.InvoiceId) ?? string.Empty,
            _ids.Encrypt(src.TenantId) ?? string.Empty,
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
        );
}
