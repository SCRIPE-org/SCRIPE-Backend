using System.Globalization;

namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// The pure pricing-calculation core (Wave 2B Implementation Master Plan §5, Slice C). Decides
/// what a <see cref="PricingRequest"/> costs given already-fetched candidates, or explains exactly
/// why it cannot be priced. This class never touches a database, never calls the clock, and never
/// throws for a legitimate domain outcome — every reachable "no price" result is a structured
/// <see cref="PriceCalculation"/>, not an exception or a zero. It is the pricing-engine sibling of
/// <c>ResourceSchedulingBooking.Domain.ConflictEngine.ConflictEvaluator</c>: an immutable-record
/// input/output contract, one pure static function, a structured result distinguishing success
/// from a specific named failure, fully unit-testable without a database.
///
/// <b>Precedence (Architecture Map §8, highest first), as implemented:</b>
/// <list type="number">
/// <item><description>Tier 1 — <see cref="CandidateAgreementRate"/>. The Architecture Map's
/// precedence list actually names two steps here ("explicit active agreement rate" and
/// "customer-specific contracted price"), but the Architecture Map's own aggregate catalogue
/// (§4.3) has exactly one entity for both — <c>CustomerAgreementRate</c> — so this engine treats
/// them as one tier, matching the work-package brief's own paraphrase ("agreement rate
/// (customer-specific negotiated rate) wins over any promo/discount"). Disclosed as a judgment
/// call in the work-package report.</description></item>
/// <item><description>Tier 2 — <see cref="CandidateDiscountRule"/>, evaluated against whichever
/// base resolves from tier 3 or 4. Never against tier 1: an agreement rate is a final negotiated
/// rate, not a base a promotion further reduces.</description></item>
/// <item><description>Tier 3 — <see cref="CandidatePricingRule"/> (a site/resource price-book
/// rule).</description></item>
/// <item><description>Tier 4 — <see cref="CandidatePriceBook"/> (the offering's plain default
/// price-book entry).</description></item>
/// <item><description>Otherwise — <see cref="PriceCalculation.Unpriceable"/>. Never a fallback to
/// zero (Architecture Map §8, step 6).</description></item>
/// </list>
///
/// <b>Why a discount is a reduction, not a fifth base-price source</b> (the precedence list reads
/// "promo/discount rule wins over a price-book rule", which could be misread as "a discount
/// replaces the book rule outright"): the same Architecture Map §8 section opens with an additive
/// formula, <c>QuotedAmount = BaseRate(...) + ... − Discounts + Taxes + RoundingAdjustment</c>,
/// which subtracts discounts from a base rather than treating them as an alternate base. This
/// engine reconciles the two by reading "wins over" as "an applicable discount's *discounted*
/// result is what is reported as the resolved price, in place of the plain undiscounted book-rule
/// result" — i.e. a discount is always evaluated and, when eligible, always taken, never optional
/// once a lower base tier would otherwise stand undiscounted. Disclosed as a judgment call.
///
/// <b>Rounding and stacking:</b> see <see cref="CurrencyPrecision"/> and
/// <see cref="PricingEngine.StackingPolicy"/> for the exact rules and their citations/judgment
/// calls.
///
/// <b>Deliberately out of scope</b> for this slice (see the work-package report): the
/// Architecture Map's other <c>QuotedAmount</c> terms — <c>TimeBandAdjustment</c>,
/// <c>UsageAdjustment</c>, <c>AddOnAmounts</c>, <c>Capacity/ParticipantAdjustment</c>,
/// <c>ContractAdjustment</c>, <c>Taxes</c> — have no formula, schema, or candidate shape specified
/// anywhere in the required reading (Architecture Map, Implementation Master Plan §5 Slice C,
/// Test/Security/Migration Matrix), and the work package's own concrete deliverable list and exit
/// gate name only precedence, stacking, currency/rounding, and unpriceable rejection. Each
/// candidate's <c>UnitPrice</c>/<c>Value</c> is therefore the caller's already-fully-resolved
/// per-unit figure; this engine multiplies by <see cref="PricingRequest.Quantity"/> and nothing
/// else. A future work package can extend the candidate shapes and this function without breaking
/// callers, the same way <c>ConflictEvaluator</c>'s own doc comment anticipates composite/graph
/// support landing later.
/// </summary>
public static class PricingEvaluator
{
    public static PriceCalculation Evaluate(
        PricingRequest request,
        IReadOnlyList<CandidateAgreementRate> agreementRates,
        IReadOnlyList<CandidatePricingRule> pricingRules,
        IReadOnlyList<CandidatePriceBook> priceBooks,
        IReadOnlyList<CandidateDiscountRule> discountRules)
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
                classifiedAgreements, winner, PricingTier.AgreementRate,
                c => c.AgreementRateId, c => c.UnitPrice,
                "Active agreement rate for this party and offering - highest precedence tier, applied as-is.",
                winnerId => $"Superseded by agreement rate {winnerId}, which is effective more recently.");
            var ruleEntries = MarkAllSuperseded(
                ClassifyPricingRules(request, pricingRules), PricingTier.PricingRule, r => r.PricingRuleId,
                $"Not evaluated - agreement rate {winner.AgreementRateId} takes precedence over price-book rules.");
            var bookEntries = MarkAllSuperseded(
                ClassifyPriceBooks(request, priceBooks), PricingTier.PriceBook, b => b.PriceBookId,
                $"Not evaluated - agreement rate {winner.AgreementRateId} takes precedence over price-book entries.");
            var discountEntries = discountRules
                .Select(d => new PricingTraceEntry(PricingTier.DiscountRule, d.DiscountRuleId, false,
                    $"Not applied - agreement rate {winner.AgreementRateId} takes precedence over all discounts."))
                .ToList();

            var subtotal = winner.UnitPrice * request.Quantity;
            var amount = CurrencyPrecision.Round(subtotal, request.CurrencyCode);

            return PriceCalculation.Priced(
                request.OfferingId, request.PartyId, request.CurrencyCode,
                subtotal, discountTotal: 0m, amount,
                PricingTier.AgreementRate, winner.AgreementRateId,
                $"Priced at {FormatAmount(amount)} {request.CurrencyCode} from active agreement rate " +
                $"{winner.AgreementRateId} (highest precedence tier).",
                Concat(agreementEntries, ruleEntries, bookEntries, discountEntries));
        }

        var agreementIneligibleEntries = MarkAllIneligible(classifiedAgreements, PricingTier.AgreementRate, c => c.AgreementRateId);

        var classifiedRules = ClassifyPricingRules(request, pricingRules);
        var eligibleRules = Eligible(classifiedRules);

        // Tier 3: the highest-priority condition-eligible price-book rule.
        if (eligibleRules.Count > 0)
        {
            var winner = eligibleRules[0];

            var ruleEntries = BuildTierEntries(
                classifiedRules, winner, PricingTier.PricingRule,
                r => r.PricingRuleId, r => r.UnitPrice,
                "Highest-priority condition-eligible price-book rule for this offering.",
                winnerId => $"Superseded by pricing rule {winnerId}, which has higher priority.");
            var bookEntries = MarkAllSuperseded(
                ClassifyPriceBooks(request, priceBooks), PricingTier.PriceBook, b => b.PriceBookId,
                $"Not applied - pricing rule {winner.PricingRuleId} already resolved the price for this request.");

            return PricedFromBase(
                request, winner.UnitPrice, PricingTier.PricingRule, winner.PricingRuleId, discountRules,
                Concat(agreementIneligibleEntries, ruleEntries, bookEntries),
                $"Priced from price-book rule {winner.PricingRuleId} (site/resource rule tier).");
        }

        var ruleIneligibleEntries = MarkAllIneligible(classifiedRules, PricingTier.PricingRule, r => r.PricingRuleId);

        var classifiedBooks = ClassifyPriceBooks(request, priceBooks);
        var eligibleBooks = Eligible(classifiedBooks);

        // Tier 4: the offering's plain default price-book entry.
        if (eligibleBooks.Count > 0)
        {
            var winner = eligibleBooks[0];

            var bookEntries = BuildTierEntries(
                classifiedBooks, winner, PricingTier.PriceBook,
                b => b.PriceBookId, b => b.UnitPrice,
                "Highest-priority applicable price-book default entry for this offering.",
                winnerId => $"Superseded by price-book entry {winnerId}, which has higher priority.");

            return PricedFromBase(
                request, winner.UnitPrice, PricingTier.PriceBook, winner.PriceBookId, discountRules,
                Concat(agreementIneligibleEntries, ruleIneligibleEntries, bookEntries),
                $"Priced from the offering's default price-book entry {winner.PriceBookId} (lowest priced tier).");
        }

        // Nothing resolved at any tier: explicit unpriceable rejection, never zero.
        var bookIneligibleEntries = MarkAllIneligible(classifiedBooks, PricingTier.PriceBook, b => b.PriceBookId);
        var discountSkippedEntries = discountRules
            .Select(d => new PricingTraceEntry(PricingTier.DiscountRule, d.DiscountRuleId, false,
                "Not applicable - no agreement rate, pricing rule, or price-book entry resolved a base price to discount."))
            .ToList();

        return PriceCalculation.Unpriceable(
            request.OfferingId, request.PartyId,
            PricingRejectionReason.NoApplicablePriceSource,
            "No active agreement rate, condition-eligible pricing rule, or price-book default entry " +
            "resolved a price for this offering, party, currency, and instant. See Trace for each " +
            "candidate's specific reason.",
            Concat(agreementIneligibleEntries, ruleIneligibleEntries, bookIneligibleEntries, discountSkippedEntries));
    }

    /// <summary>Shared tail for the two tiers that CAN be discounted (PricingRule, PriceBook):
    /// resolves and applies eligible discounts against <paramref name="winningUnitPrice"/> *
    /// quantity, rounds exactly once, and assembles the final <see cref="PriceCalculation"/>.</summary>
    private static PriceCalculation PricedFromBase(
        PricingRequest request,
        decimal winningUnitPrice,
        PricingTier winningTier,
        Guid winningCandidateId,
        IReadOnlyList<CandidateDiscountRule> discountRules,
        List<PricingTraceEntry> baseTrace,
        string explanationPrefix)
    {
        var subtotal = winningUnitPrice * request.Quantity;
        var (discountEntries, discountTotal, runningAmount) = ResolveDiscounts(request, discountRules, subtotal);
        var amount = CurrencyPrecision.Round(runningAmount, request.CurrencyCode);

        var explanation = discountTotal > 0m
            ? $"{explanationPrefix} {FormatAmount(discountTotal)} {request.CurrencyCode} in discounts applied. " +
              $"Final price {FormatAmount(amount)} {request.CurrencyCode}."
            : $"{explanationPrefix} No eligible discount applied. Final price {FormatAmount(amount)} {request.CurrencyCode}.";

        return PriceCalculation.Priced(
            request.OfferingId, request.PartyId, request.CurrencyCode,
            subtotal, discountTotal, amount,
            winningTier, winningCandidateId,
            explanation,
            Concat(baseTrace, discountEntries));
    }

    /// <summary>
    /// Resolves the discount stack against <paramref name="baseAmount"/>, single pass, in the
    /// same deterministic priority order used for trace-building (see
    /// <see cref="PricingEngine.StackingPolicy"/> for the exact combination rule). Rounding is
    /// deliberately NOT applied here — only the final caller-facing amount is rounded, once, so a
    /// chain of stacked discounts always computes on full decimal precision.
    /// </summary>
    private static (List<PricingTraceEntry> Entries, decimal DiscountTotal, decimal RunningAmount) ResolveDiscounts(
        PricingRequest request, IReadOnlyList<CandidateDiscountRule> discountRules, decimal baseAmount)
    {
        var classified = ClassifyDiscounts(request, discountRules);
        var eligible = Eligible(classified);
        var entries = new List<PricingTraceEntry>(classified.Count);

        if (eligible.Count == 0)
        {
            foreach (var (candidate, ineligibleReason) in classified)
                entries.Add(new PricingTraceEntry(PricingTier.DiscountRule, candidate.DiscountRuleId, false, ineligibleReason!));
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
                entries.Add(new PricingTraceEntry(PricingTier.DiscountRule, candidate.DiscountRuleId, false, ineligibleReason));
                continue;
            }

            var isFirstEligible = !sawFirstEligible;
            sawFirstEligible = true;

            var inStack = topPolicy == StackingPolicy.Exclusive
                ? isFirstEligible
                : candidate.StackingPolicy == StackingPolicy.Cumulative;

            if (!inStack)
            {
                var reason = topPolicy == StackingPolicy.Exclusive
                    ? $"Superseded by an exclusive higher-priority discount {topId}."
                    : "Not applied - exclusive discounts do not combine with others in a cumulative stack.";
                entries.Add(new PricingTraceEntry(PricingTier.DiscountRule, candidate.DiscountRuleId, false, reason));
                continue;
            }

            var nominal = candidate.CalculationType == DiscountCalculationType.PercentageOff
                ? runningAmount * candidate.Value
                : candidate.Value;
            var applied = Math.Min(Math.Max(nominal, 0m), runningAmount);
            runningAmount -= applied;

            var appliedReason = candidate.CalculationType == DiscountCalculationType.PercentageOff
                ? $"Applied {FormatPercentage(candidate.Value)}% off ({FormatAmount(applied)} {request.CurrencyCode})."
                : $"Applied a fixed {FormatAmount(applied)} {request.CurrencyCode} discount.";
            entries.Add(new PricingTraceEntry(PricingTier.DiscountRule, candidate.DiscountRuleId, true, appliedReason, applied));
        }

        return (entries, baseAmount - runningAmount, runningAmount);
    }

    // ----- Classification (structural eligibility, independent of what wins) -----

    private static List<(CandidateAgreementRate Candidate, string? IneligibleReason)> ClassifyAgreementRates(
        PricingRequest request, IReadOnlyList<CandidateAgreementRate> candidates) =>
        candidates
            .OrderByDescending(c => c.EffectiveFromUtc)
            .ThenBy(c => c.AgreementRateId)
            .Select(c => (c, AgreementIneligibleReason(request, c)))
            .ToList();

    private static string? AgreementIneligibleReason(PricingRequest request, CandidateAgreementRate c)
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this agreement rate is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (c.PartyId != request.PartyId)
            return $"Party mismatch: this agreement rate was negotiated with party {c.PartyId}, the request is for party {request.PartyId}.";
        if (!CurrencyMatches(c.CurrencyCode, request.CurrencyCode))
            return CurrencyMismatchReason(c.CurrencyCode, request.CurrencyCode);
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        return null;
    }

    private static List<(CandidatePricingRule Candidate, string? IneligibleReason)> ClassifyPricingRules(
        PricingRequest request, IReadOnlyList<CandidatePricingRule> candidates) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.PricingRuleId)
            .Select(c => (c, PricingRuleIneligibleReason(request, c)))
            .ToList();

    private static string? PricingRuleIneligibleReason(PricingRequest request, CandidatePricingRule c)
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this pricing rule is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (!CurrencyMatches(c.CurrencyCode, request.CurrencyCode))
            return CurrencyMismatchReason(c.CurrencyCode, request.CurrencyCode);
        if (!c.ConditionsMatched)
            return "Conditions not matched.";
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        return null;
    }

    private static List<(CandidatePriceBook Candidate, string? IneligibleReason)> ClassifyPriceBooks(
        PricingRequest request, IReadOnlyList<CandidatePriceBook> candidates) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.PriceBookId)
            .Select(c => (c, PriceBookIneligibleReason(request, c)))
            .ToList();

    private static string? PriceBookIneligibleReason(PricingRequest request, CandidatePriceBook c)
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this price-book entry is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (!CurrencyMatches(c.CurrencyCode, request.CurrencyCode))
            return CurrencyMismatchReason(c.CurrencyCode, request.CurrencyCode);
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        return null;
    }

    private static List<(CandidateDiscountRule Candidate, string? IneligibleReason)> ClassifyDiscounts(
        PricingRequest request, IReadOnlyList<CandidateDiscountRule> candidates) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.DiscountRuleId)
            .Select(c => (c, DiscountIneligibleReason(request, c)))
            .ToList();

    private static string? DiscountIneligibleReason(PricingRequest request, CandidateDiscountRule c)
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this discount is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (!c.ConditionsMatched)
            return "Conditions not matched.";
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        if (c.CalculationType == DiscountCalculationType.AmountOff && !CurrencyMatches(c.CurrencyCode!, request.CurrencyCode))
            return CurrencyMismatchReason(c.CurrencyCode!, request.CurrencyCode);
        return null;
    }

    // ----- Shared trace-assembly helpers -----

    private static List<T> Eligible<T>(List<(T Candidate, string? IneligibleReason)> classified) =>
        classified.Where(x => x.IneligibleReason is null).Select(x => x.Candidate).ToList();

    /// <summary>Builds one trace entry per classified candidate at a tier that has an outright
    /// winner: the winner is marked applied, structurally ineligible candidates keep their real
    /// reason, and every other structurally-eligible candidate is marked superseded by the
    /// winner.</summary>
    private static List<PricingTraceEntry> BuildTierEntries<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        T winner,
        PricingTier tier,
        Func<T, Guid> idSelector,
        Func<T, decimal> unitPriceSelector,
        string wonReason,
        Func<Guid, string> supersededReasonForSameTier)
    {
        var winnerId = idSelector(winner);
        var entries = new List<PricingTraceEntry>(classified.Count);

        foreach (var (candidate, ineligibleReason) in classified)
        {
            var candidateId = idSelector(candidate);
            if (ineligibleReason is not null)
                entries.Add(new PricingTraceEntry(tier, candidateId, false, ineligibleReason));
            else if (candidateId == winnerId)
                entries.Add(new PricingTraceEntry(tier, candidateId, true, wonReason, unitPriceSelector(candidate)));
            else
                entries.Add(new PricingTraceEntry(tier, candidateId, false, supersededReasonForSameTier(winnerId)));
        }

        return entries;
    }

    /// <summary>A higher tier already won: every candidate at this tier is marked not-applied.
    /// Structurally ineligible candidates keep their real (still-true) reason; structurally
    /// eligible ones get the generic cross-tier superseded reason.</summary>
    private static List<PricingTraceEntry> MarkAllSuperseded<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        PricingTier tier,
        Func<T, Guid> idSelector,
        string supersededReason) =>
        classified
            .Select(x => new PricingTraceEntry(tier, idSelector(x.Candidate), false, x.IneligibleReason ?? supersededReason))
            .ToList();

    /// <summary>This tier's own eligible set was empty: every classified candidate here is
    /// genuinely structurally ineligible, so its real reason is used verbatim.</summary>
    private static List<PricingTraceEntry> MarkAllIneligible<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        PricingTier tier,
        Func<T, Guid> idSelector) =>
        classified
            .Select(x => new PricingTraceEntry(
                tier, idSelector(x.Candidate), false,
                x.IneligibleReason ?? "No eligible candidate at this tier was selected as the winner."))
            .ToList();

    private static List<PricingTraceEntry> Concat(params List<PricingTraceEntry>[] lists) =>
        lists.SelectMany(l => l).ToList();

    private static bool CurrencyMatches(string candidateCurrency, string requestCurrency) =>
        string.Equals(candidateCurrency, requestCurrency, StringComparison.Ordinal);

    private static string CurrencyMismatchReason(string candidateCurrency, string requestCurrency) =>
        $"Currency mismatch: candidate is denominated in {candidateCurrency}, the request asked for {requestCurrency}.";

    private static string NotEffectiveReason(DateTime fromUtc, DateTime? toUtc, DateTime asOfUtc) =>
        $"Not effective at {asOfUtc.ToString("O", CultureInfo.InvariantCulture)}: effective window is " +
        $"[{fromUtc.ToString("O", CultureInfo.InvariantCulture)}, " +
        $"{(toUtc.HasValue ? toUtc.Value.ToString("O", CultureInfo.InvariantCulture) : "open-ended")}).";

    private static string FormatAmount(decimal amount) => amount.ToString("0.####", CultureInfo.InvariantCulture);

    private static string FormatPercentage(decimal fraction) => (fraction * 100).ToString("0.##", CultureInfo.InvariantCulture);
}
