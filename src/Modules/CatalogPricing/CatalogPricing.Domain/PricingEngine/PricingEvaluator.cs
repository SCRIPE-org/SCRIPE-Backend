using System.Globalization;

namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// The pure pricing-calculation engine. Decides what a <see cref="PricingRequest"/> costs given
/// candidate rates, price books, pricing rules, and discount rules, or explains why it cannot be priced.
/// This class operates entirely in memory without database queries, time dependencies, or exceptions
/// for domain outcomes — every unpriceable outcome yields a structured <see cref="PriceCalculation"/>.
///
/// <para>
/// <b>Evaluation Precedence (highest priority first):</b>
/// <list type="number">
/// <item><description>Tier 1 — <see cref="CandidateAgreementRate"/>: Explicit active customer-specific agreement rate.
/// Supersedes all price books, pricing rules, and discounts.</description></item>
/// <item><description>Tier 2 — <see cref="CandidateDiscountRule"/>: Evaluated against base prices from Tier 3 or Tier 4.</description></item>
/// <item><description>Tier 3 — <see cref="CandidatePricingRule"/>: Site- or resource-specific pricing rule.</description></item>
/// <item><description>Tier 4 — <see cref="CandidatePriceBook"/>: Default offering price-book entry.</description></item>
/// <item><description>Otherwise — <see cref="PriceCalculation.Unpriceable"/>: No fallback to zero.</description></item>
/// </list>
/// </para>
/// </summary>
public static partial class PricingEvaluator
{
    /// <summary>
    /// Evaluates candidate rates, rules, price books, and discounts against a pricing request.
    /// </summary>
    /// <param name="request">The pricing request detailing offering, party, quantity, currency, and timestamp.</param>
    /// <param name="agreementRates">Candidate agreement rates available for consideration.</param>
    /// <param name="pricingRules">Candidate site and resource pricing rules.</param>
    /// <param name="priceBooks">Candidate price book entries.</param>
    /// <param name="discountRules">Candidate promotional and volume discount rules.</param>
    /// <returns>A deterministic <see cref="PriceCalculation"/> describing the pricing result or unpriceable reason.</returns>
    /// <exception cref="ArgumentNullException">Thrown if any argument is null.</exception>
    public static PriceCalculation Evaluate(
        PricingRequest request,
        IReadOnlyList<CandidateAgreementRate> agreementRates,
        IReadOnlyList<CandidatePricingRule> pricingRules,
        IReadOnlyList<CandidatePriceBook> priceBooks,
        IReadOnlyList<CandidateDiscountRule> discountRules
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(agreementRates);
        ArgumentNullException.ThrowIfNull(pricingRules);
        ArgumentNullException.ThrowIfNull(priceBooks);
        ArgumentNullException.ThrowIfNull(discountRules);

        var classifiedAgreements = ClassifyAgreementRates(request, agreementRates);
        var eligibleAgreements = Eligible(classifiedAgreements);

        // Tier 1: an active agreement rate wins outright and skips discounting entirely.
        if (eligibleAgreements.Count > 0)
        {
            var winner = eligibleAgreements[0];

            var agreementEntries = BuildTierEntries(
                classifiedAgreements,
                winner,
                PricingTier.AgreementRate,
                c => c.AgreementRateId,
                c => c.UnitPrice,
                "Active agreement rate for this party and offering - highest precedence tier, applied as-is.",
                winnerId =>
                    $"Superseded by agreement rate {winnerId}, which is effective more recently."
            );
            var ruleEntries = MarkAllSuperseded(
                ClassifyPricingRules(request, pricingRules),
                PricingTier.PricingRule,
                r => r.PricingRuleId,
                $"Not evaluated - agreement rate {winner.AgreementRateId} takes precedence over price-book rules."
            );
            var bookEntries = MarkAllSuperseded(
                ClassifyPriceBooks(request, priceBooks),
                PricingTier.PriceBook,
                b => b.PriceBookId,
                $"Not evaluated - agreement rate {winner.AgreementRateId} takes precedence over price-book entries."
            );
            var discountEntries = discountRules
                .Select(d => new PricingTraceEntry(
                    PricingTier.DiscountRule,
                    d.DiscountRuleId,
                    false,
                    $"Not applied - agreement rate {winner.AgreementRateId} takes precedence over all discounts."
                ))
                .ToList();

            var subtotal = winner.UnitPrice * request.Quantity;
            var amount = CurrencyPrecision.Round(subtotal, request.CurrencyCode);

            return PriceCalculation.Priced(
                request.OfferingId,
                request.PartyId,
                request.CurrencyCode,
                subtotal,
                discountTotal: 0m,
                amount,
                PricingTier.AgreementRate,
                winner.AgreementRateId,
                $"Priced at {FormatAmount(amount)} {request.CurrencyCode} from active agreement rate "
                    + $"{winner.AgreementRateId} (highest precedence tier).",
                Concat(agreementEntries, ruleEntries, bookEntries, discountEntries)
            );
        }

        var agreementIneligibleEntries = MarkAllIneligible(
            classifiedAgreements,
            PricingTier.AgreementRate,
            c => c.AgreementRateId
        );

        var classifiedRules = ClassifyPricingRules(request, pricingRules);
        var eligibleRules = Eligible(classifiedRules);

        // Tier 3: the highest-priority condition-eligible price-book rule.
        if (eligibleRules.Count > 0)
        {
            var winner = eligibleRules[0];

            var ruleEntries = BuildTierEntries(
                classifiedRules,
                winner,
                PricingTier.PricingRule,
                r => r.PricingRuleId,
                r => r.UnitPrice,
                "Highest-priority condition-eligible price-book rule for this offering.",
                winnerId => $"Superseded by pricing rule {winnerId}, which has higher priority."
            );
            var bookEntries = MarkAllSuperseded(
                ClassifyPriceBooks(request, priceBooks),
                PricingTier.PriceBook,
                b => b.PriceBookId,
                $"Not applied - pricing rule {winner.PricingRuleId} already resolved the price for this request."
            );

            return PricedFromBase(
                request,
                winner.UnitPrice,
                PricingTier.PricingRule,
                winner.PricingRuleId,
                discountRules,
                Concat(agreementIneligibleEntries, ruleEntries, bookEntries),
                $"Priced from price-book rule {winner.PricingRuleId} (site/resource rule tier)."
            );
        }

        var ruleIneligibleEntries = MarkAllIneligible(
            classifiedRules,
            PricingTier.PricingRule,
            r => r.PricingRuleId
        );

        var classifiedBooks = ClassifyPriceBooks(request, priceBooks);
        var eligibleBooks = Eligible(classifiedBooks);

        // Tier 4: the offering's plain default price-book entry.
        if (eligibleBooks.Count > 0)
        {
            var winner = eligibleBooks[0];

            var bookEntries = BuildTierEntries(
                classifiedBooks,
                winner,
                PricingTier.PriceBook,
                b => b.PriceBookId,
                b => b.UnitPrice,
                "Highest-priority applicable price-book default entry for this offering.",
                winnerId => $"Superseded by price-book entry {winnerId}, which has higher priority."
            );

            return PricedFromBase(
                request,
                winner.UnitPrice,
                PricingTier.PriceBook,
                winner.PriceBookId,
                discountRules,
                Concat(agreementIneligibleEntries, ruleIneligibleEntries, bookEntries),
                $"Priced from the offering's default price-book entry {winner.PriceBookId} (lowest priced tier)."
            );
        }

        // Nothing resolved at any tier: explicit unpriceable rejection, never zero.
        var bookIneligibleEntries = MarkAllIneligible(
            classifiedBooks,
            PricingTier.PriceBook,
            b => b.PriceBookId
        );
        var discountSkippedEntries = discountRules
            .Select(d => new PricingTraceEntry(
                PricingTier.DiscountRule,
                d.DiscountRuleId,
                false,
                "Not applicable - no agreement rate, pricing rule, or price-book entry resolved a base price to discount."
            ))
            .ToList();

        return PriceCalculation.Unpriceable(
            request.OfferingId,
            request.PartyId,
            PricingRejectionReason.NoApplicablePriceSource,
            "No active agreement rate, condition-eligible pricing rule, or price-book default entry "
                + "resolved a price for this offering, party, currency, and instant. See Trace for each "
                + "candidate's specific reason.",
            Concat(
                agreementIneligibleEntries,
                ruleIneligibleEntries,
                bookIneligibleEntries,
                discountSkippedEntries
            )
        );
    }

    /// <summary>
    /// Shared resolution tail for tiers eligible for discounting (PricingRule, PriceBook).
    /// Resolves and applies eligible discounts against winning unit price times quantity, rounds once, and returns the result.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="winningUnitPrice">The unit price from the winning base tier.</param>
    /// <param name="winningTier">The winning base tier.</param>
    /// <param name="winningCandidateId">The identifier of the winning base candidate.</param>
    /// <param name="discountRules">Candidate discount rules.</param>
    /// <param name="baseTrace">Accumulated trace entries from base tier evaluation.</param>
    /// <param name="explanationPrefix">Prefix text for the explanation string.</param>
    /// <returns>A priced <see cref="PriceCalculation"/> with applied discounts and trace.</returns>
    private static PriceCalculation PricedFromBase(
        PricingRequest request,
        decimal winningUnitPrice,
        PricingTier winningTier,
        Guid winningCandidateId,
        IReadOnlyList<CandidateDiscountRule> discountRules,
        List<PricingTraceEntry> baseTrace,
        string explanationPrefix
    )
    {
        var subtotal = winningUnitPrice * request.Quantity;
        var (discountEntries, discountTotal, runningAmount) = ResolveDiscounts(
            request,
            discountRules,
            subtotal
        );
        var amount = CurrencyPrecision.Round(runningAmount, request.CurrencyCode);

        var explanation =
            discountTotal > 0m
                ? $"{explanationPrefix} {FormatAmount(discountTotal)} {request.CurrencyCode} in discounts applied. "
                    + $"Final price {FormatAmount(amount)} {request.CurrencyCode}."
                : $"{explanationPrefix} No eligible discount applied. Final price {FormatAmount(amount)} {request.CurrencyCode}.";

        return PriceCalculation.Priced(
            request.OfferingId,
            request.PartyId,
            request.CurrencyCode,
            subtotal,
            discountTotal,
            amount,
            winningTier,
            winningCandidateId,
            explanation,
            Concat(baseTrace, discountEntries)
        );
    }

    /// <summary>
    /// Resolves the discount stack against a base amount in deterministic priority order.
    /// Full decimal precision is preserved across stack evaluation before final rounding.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="discountRules">The candidate discount rules.</param>
    /// <param name="baseAmount">The base subtotal before discounts.</param>
    /// <returns>A tuple containing trace entries, the total discount amount, and the remaining amount.</returns>
    private static (
        List<PricingTraceEntry> Entries,
        decimal DiscountTotal,
        decimal RunningAmount
    ) ResolveDiscounts(
        PricingRequest request,
        IReadOnlyList<CandidateDiscountRule> discountRules,
        decimal baseAmount
    )
    {
        var classified = ClassifyDiscounts(request, discountRules);
        var eligible = Eligible(classified);
        var entries = new List<PricingTraceEntry>(classified.Count);

        if (eligible.Count == 0)
        {
            foreach (var (candidate, ineligibleReason) in classified)
                entries.Add(
                    new PricingTraceEntry(
                        PricingTier.DiscountRule,
                        candidate.DiscountRuleId,
                        false,
                        ineligibleReason!
                    )
                );
            return (entries, 0m, baseAmount);
        }

        var topPolicy = eligible[0].StackingPolicy;
        var topId = eligible[0].DiscountRuleId;
        var runningAmount = baseAmount;
        var sawFirstEligible = false;

        foreach (var (candidate, ineligibleReason) in classified)
        {
            if (ineligibleReason is not null)
            {
                entries.Add(
                    new PricingTraceEntry(
                        PricingTier.DiscountRule,
                        candidate.DiscountRuleId,
                        false,
                        ineligibleReason
                    )
                );
                continue;
            }

            var isFirstEligible = !sawFirstEligible;
            sawFirstEligible = true;

            var inStack =
                topPolicy == StackingPolicy.Exclusive
                    ? isFirstEligible
                    : candidate.StackingPolicy == StackingPolicy.Cumulative;

            if (!inStack)
            {
                var reason =
                    topPolicy == StackingPolicy.Exclusive
                        ? $"Superseded by an exclusive higher-priority discount {topId}."
                        : "Not applied - exclusive discounts do not combine with others in a cumulative stack.";
                entries.Add(
                    new PricingTraceEntry(
                        PricingTier.DiscountRule,
                        candidate.DiscountRuleId,
                        false,
                        reason
                    )
                );
                continue;
            }

            var nominal =
                candidate.CalculationType == DiscountCalculationType.PercentageOff
                    ? runningAmount * candidate.Value
                    : candidate.Value;
            var applied = Math.Min(Math.Max(nominal, 0m), runningAmount);
            runningAmount -= applied;

            var appliedReason =
                candidate.CalculationType == DiscountCalculationType.PercentageOff
                    ? $"Applied {FormatPercentage(candidate.Value)}% off ({FormatAmount(applied)} {request.CurrencyCode})."
                    : $"Applied a fixed {FormatAmount(applied)} {request.CurrencyCode} discount.";
            entries.Add(
                new PricingTraceEntry(
                    PricingTier.DiscountRule,
                    candidate.DiscountRuleId,
                    true,
                    appliedReason,
                    applied
                )
            );
        }

        return (entries, baseAmount - runningAmount, runningAmount);
    }
}
