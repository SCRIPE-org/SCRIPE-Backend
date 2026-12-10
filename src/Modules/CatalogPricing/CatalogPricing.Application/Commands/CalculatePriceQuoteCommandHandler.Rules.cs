using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.PricingEngine;
using Core.Application.Common;
using Core.Application.Localization;
using EngineDiscountCalculationType = CatalogPricing.Domain.PricingEngine.DiscountCalculationType;
using EngineStackingPolicy = CatalogPricing.Domain.PricingEngine.StackingPolicy;
using EntityDiscountCalculationType = CatalogPricing.Domain.Entities.DiscountCalculationType;
using EntityStackingPolicy = CatalogPricing.Domain.Entities.StackingPolicy;

namespace CatalogPricing.Application.Commands;

public sealed partial class CalculatePriceQuoteCommandHandler
{
    private async Task<Result<IReadOnlyList<CandidatePricingRule>>> PreparePricingRulesAsync(
        Guid tenantId,
        IReadOnlyList<PricingRule> rules,
        CancellationToken ct
    )
    {
        if (rules.Count == 0)
            return Array.Empty<CandidatePricingRule>();

        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(
                tenantId,
                "CatalogPricing.DynamicRules.Enabled",
                ct
            )
        )
        {
            return Error.Forbidden(ErrorCodes.FeatureDisabled, _l["pricing.dynamicRulesDisabled"]);
        }

        if (
            rules.Any(r =>
                !IsUnconditionalRuleJson(r.ConditionJson)
                || r.CalculationType != CalculationType.FixedPrice
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.conditionalRulesUnsupported"]
            );
        }

        return rules
            .Select(r => new CandidatePricingRule(
                r.Id,
                r.OfferingId,
                r.Priority,
                conditionsMatched: true,
                r.UnitPrice,
                r.CurrencyCode,
                r.EffectiveFromUtc,
                r.EffectiveToUtc
            ))
            .ToArray();
    }

    private async Task<Result<IReadOnlyList<CandidateDiscountRule>>> PrepareDiscountRulesAsync(
        Guid tenantId,
        IReadOnlyList<DiscountRule> discounts,
        CancellationToken ct
    )
    {
        if (discounts.Count == 0)
            return Array.Empty<CandidateDiscountRule>();

        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(
                tenantId,
                "CatalogPricing.TaxesDiscounts.Enabled",
                ct
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.FeatureDisabled,
                _l["pricing.taxesDiscountsDisabled"]
            );
        }

        if (discounts.Any(d => !IsUnconditionalRuleJson(d.ConditionJson)))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.conditionalRulesUnsupported"]
            );
        }

        return discounts
            .Select(d =>
            {
                var calcType =
                    d.CalculationType == EntityDiscountCalculationType.AmountOff
                        ? EngineDiscountCalculationType.AmountOff
                        : EngineDiscountCalculationType.PercentageOff;
                var stacking =
                    d.StackingPolicy == EntityStackingPolicy.Cumulative
                        ? EngineStackingPolicy.Cumulative
                        : EngineStackingPolicy.Exclusive;

                return new CandidateDiscountRule(
                    d.Id,
                    d.OfferingId,
                    d.Priority,
                    stacking,
                    calcType,
                    d.Value,
                    conditionsMatched: true,
                    d.EffectiveFromUtc,
                    d.EffectiveToUtc,
                    calcType == EngineDiscountCalculationType.PercentageOff ? null : d.CurrencyCode
                );
            })
            .ToArray();
    }

    private static bool IsUnconditionalRuleJson(string? conditionJson)
    {
        if (string.IsNullOrWhiteSpace(conditionJson))
            return true;

        var trimmed = conditionJson.Trim();
        return trimmed is "{}" or "null";
    }
}
