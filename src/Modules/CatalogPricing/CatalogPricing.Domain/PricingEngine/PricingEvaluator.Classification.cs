using System.Globalization;

namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Candidate classification, structural validation, and trace-assembly routines for <see cref="PricingEvaluator"/>.
/// </summary>
public static partial class PricingEvaluator
{
    /// <summary>
    /// Filters classified candidates to retain only those that are structurally eligible.
    /// </summary>
    /// <typeparam name="T">The candidate type.</typeparam>
    /// <param name="classified">The list of classified candidates with their optional ineligibility reasons.</param>
    /// <returns>A list of eligible candidates.</returns>
    private static List<T> Eligible<T>(List<(T Candidate, string? IneligibleReason)> classified) =>
        classified.Where(x => x.IneligibleReason is null).Select(x => x.Candidate).ToList();

    /// <summary>
    /// Classifies agreement rates in order of precedence (most recent effective date first).
    /// </summary>
    /// <param name="request">The pricing request being evaluated.</param>
    /// <param name="candidates">The available candidate agreement rates.</param>
    /// <returns>A list of candidate agreement rates with ineligibility reasons if applicable.</returns>
    private static List<(
        CandidateAgreementRate Candidate,
        string? IneligibleReason
    )> ClassifyAgreementRates(
        PricingRequest request,
        IReadOnlyList<CandidateAgreementRate> candidates
    ) =>
        candidates
            .OrderByDescending(c => c.EffectiveFromUtc)
            .ThenBy(c => c.AgreementRateId)
            .Select(c => (c, AgreementIneligibleReason(request, c)))
            .ToList();

    /// <summary>
    /// Evaluates whether an agreement rate candidate is eligible for the pricing request.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="c">The candidate agreement rate.</param>
    /// <returns>A description of the ineligibility reason, or null if eligible.</returns>
    private static string? AgreementIneligibleReason(
        PricingRequest request,
        CandidateAgreementRate c
    )
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this agreement rate is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (c.ContactId != request.ContactId)
            return $"Contact mismatch: this agreement rate was negotiated with contact {c.ContactId}, the request is for contact {request.ContactId}.";
        if (!CurrencyMatches(c.CurrencyCode, request.CurrencyCode))
            return CurrencyMismatchReason(c.CurrencyCode, request.CurrencyCode);
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        return null;
    }

    /// <summary>
    /// Classifies pricing rules in order of priority (highest priority first).
    /// </summary>
    /// <param name="request">The pricing request being evaluated.</param>
    /// <param name="candidates">The available candidate pricing rules.</param>
    /// <returns>A list of candidate pricing rules with ineligibility reasons if applicable.</returns>
    private static List<(
        CandidatePricingRule Candidate,
        string? IneligibleReason
    )> ClassifyPricingRules(
        PricingRequest request,
        IReadOnlyList<CandidatePricingRule> candidates
    ) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.PricingRuleId)
            .Select(c => (c, PricingRuleIneligibleReason(request, c)))
            .ToList();

    /// <summary>
    /// Evaluates whether a pricing rule candidate is eligible for the pricing request.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="c">The candidate pricing rule.</param>
    /// <returns>A description of the ineligibility reason, or null if eligible.</returns>
    private static string? PricingRuleIneligibleReason(
        PricingRequest request,
        CandidatePricingRule c
    )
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

    /// <summary>
    /// Classifies price books in order of priority (highest priority first).
    /// </summary>
    /// <param name="request">The pricing request being evaluated.</param>
    /// <param name="candidates">The available candidate price books.</param>
    /// <returns>A list of candidate price books with ineligibility reasons if applicable.</returns>
    private static List<(
        CandidatePriceBook Candidate,
        string? IneligibleReason
    )> ClassifyPriceBooks(PricingRequest request, IReadOnlyList<CandidatePriceBook> candidates) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.PriceBookId)
            .Select(c => (c, PriceBookIneligibleReason(request, c)))
            .ToList();

    /// <summary>
    /// Evaluates whether a price book candidate is eligible for the pricing request.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="c">The candidate price book.</param>
    /// <returns>A description of the ineligibility reason, or null if eligible.</returns>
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

    /// <summary>
    /// Classifies discount rules in order of priority (highest priority first).
    /// </summary>
    /// <param name="request">The pricing request being evaluated.</param>
    /// <param name="candidates">The available candidate discount rules.</param>
    /// <returns>A list of candidate discount rules with ineligibility reasons if applicable.</returns>
    private static List<(
        CandidateDiscountRule Candidate,
        string? IneligibleReason
    )> ClassifyDiscounts(PricingRequest request, IReadOnlyList<CandidateDiscountRule> candidates) =>
        candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.DiscountRuleId)
            .Select(c => (c, DiscountIneligibleReason(request, c)))
            .ToList();

    /// <summary>
    /// Evaluates whether a discount rule candidate is eligible for the pricing request.
    /// </summary>
    /// <param name="request">The pricing request.</param>
    /// <param name="c">The candidate discount rule.</param>
    /// <returns>A description of the ineligibility reason, or null if eligible.</returns>
    private static string? DiscountIneligibleReason(PricingRequest request, CandidateDiscountRule c)
    {
        if (c.OfferingId != request.OfferingId)
            return $"Offering mismatch: this discount is for offering {c.OfferingId}, the request is for {request.OfferingId}.";
        if (!c.ConditionsMatched)
            return "Conditions not matched.";
        if (!EffectiveWindow.IsEffective(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc))
            return NotEffectiveReason(c.EffectiveFromUtc, c.EffectiveToUtc, request.AsOfUtc);
        if (
            c.CalculationType == DiscountCalculationType.AmountOff
            && !CurrencyMatches(c.CurrencyCode!, request.CurrencyCode)
        )
            return CurrencyMismatchReason(c.CurrencyCode!, request.CurrencyCode);
        return null;
    }

    /// <summary>
    /// Builds one trace entry per classified candidate at a tier that has an outright winner:
    /// the winner is marked applied, structurally ineligible candidates keep their real reason,
    /// and every other structurally-eligible candidate is marked superseded by the winner.
    /// </summary>
    /// <typeparam name="T">The candidate type.</typeparam>
    /// <param name="classified">Classified candidates with ineligibility reasons.</param>
    /// <param name="winner">The winning candidate.</param>
    /// <param name="tier">The pricing tier.</param>
    /// <param name="idSelector">Function selecting the candidate identifier.</param>
    /// <param name="unitPriceSelector">Function selecting the unit price.</param>
    /// <param name="wonReason">Explanation text for why the candidate won.</param>
    /// <param name="supersededReasonForSameTier">Function returning the superseded reason based on winner ID.</param>
    /// <returns>A list of trace entries for the tier.</returns>
    private static List<PricingTraceEntry> BuildTierEntries<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        T winner,
        PricingTier tier,
        Func<T, Guid> idSelector,
        Func<T, decimal> unitPriceSelector,
        string wonReason,
        Func<Guid, string> supersededReasonForSameTier
    )
    {
        var winnerId = idSelector(winner);
        var entries = new List<PricingTraceEntry>(classified.Count);

        foreach (var (candidate, ineligibleReason) in classified)
        {
            var candidateId = idSelector(candidate);
            if (ineligibleReason is not null)
                entries.Add(new PricingTraceEntry(tier, candidateId, false, ineligibleReason));
            else if (candidateId == winnerId)
                entries.Add(
                    new PricingTraceEntry(
                        tier,
                        candidateId,
                        true,
                        wonReason,
                        unitPriceSelector(candidate)
                    )
                );
            else
                entries.Add(
                    new PricingTraceEntry(
                        tier,
                        candidateId,
                        false,
                        supersededReasonForSameTier(winnerId)
                    )
                );
        }

        return entries;
    }

    /// <summary>
    /// Marks all candidates at a tier as superseded because a higher-priority tier already won.
    /// Structurally ineligible candidates keep their real reason; structurally eligible ones receive the superseded reason.
    /// </summary>
    /// <typeparam name="T">The candidate type.</typeparam>
    /// <param name="classified">Classified candidates.</param>
    /// <param name="tier">The pricing tier.</param>
    /// <param name="idSelector">Function selecting the candidate identifier.</param>
    /// <param name="supersededReason">The explanation reason for why the tier was superseded.</param>
    /// <returns>A list of trace entries.</returns>
    private static List<PricingTraceEntry> MarkAllSuperseded<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        PricingTier tier,
        Func<T, Guid> idSelector,
        string supersededReason
    ) =>
        classified
            .Select(x => new PricingTraceEntry(
                tier,
                idSelector(x.Candidate),
                false,
                x.IneligibleReason ?? supersededReason
            ))
            .ToList();

    /// <summary>
    /// Marks all candidates at a tier as ineligible when no eligible candidate was selected.
    /// </summary>
    /// <typeparam name="T">The candidate type.</typeparam>
    /// <param name="classified">Classified candidates.</param>
    /// <param name="tier">The pricing tier.</param>
    /// <param name="idSelector">Function selecting the candidate identifier.</param>
    /// <returns>A list of trace entries.</returns>
    private static List<PricingTraceEntry> MarkAllIneligible<T>(
        List<(T Candidate, string? IneligibleReason)> classified,
        PricingTier tier,
        Func<T, Guid> idSelector
    ) =>
        classified
            .Select(x => new PricingTraceEntry(
                tier,
                idSelector(x.Candidate),
                false,
                x.IneligibleReason
                    ?? "No eligible candidate at this tier was selected as the winner."
            ))
            .ToList();

    /// <summary>
    /// Concatenates multiple lists of pricing trace entries into a single ordered list.
    /// </summary>
    /// <param name="lists">The lists of trace entries to concatenate.</param>
    /// <returns>A consolidated list of trace entries.</returns>
    private static List<PricingTraceEntry> Concat(params List<PricingTraceEntry>[] lists) =>
        lists.SelectMany(l => l).ToList();

    /// <summary>
    /// Checks whether two currency codes match under ordinal comparison.
    /// </summary>
    /// <param name="candidateCurrency">The candidate currency code.</param>
    /// <param name="requestCurrency">The requested currency code.</param>
    /// <returns>True if currencies match; otherwise false.</returns>
    private static bool CurrencyMatches(string candidateCurrency, string requestCurrency) =>
        string.Equals(candidateCurrency, requestCurrency, StringComparison.Ordinal);

    /// <summary>
    /// Formats a standardized currency mismatch error reason.
    /// </summary>
    /// <param name="candidateCurrency">The candidate currency code.</param>
    /// <param name="requestCurrency">The requested currency code.</param>
    /// <returns>The formatted reason string.</returns>
    private static string CurrencyMismatchReason(
        string candidateCurrency,
        string requestCurrency
    ) =>
        $"Currency mismatch: candidate is denominated in {candidateCurrency}, the request asked for {requestCurrency}.";

    /// <summary>
    /// Formats a standardized reason explaining why a candidate is outside its effective time window.
    /// </summary>
    /// <param name="fromUtc">The start of the candidate's effective window.</param>
    /// <param name="toUtc">The optional end of the candidate's effective window.</param>
    /// <param name="asOfUtc">The evaluation instant.</param>
    /// <returns>The formatted reason string.</returns>
    private static string NotEffectiveReason(DateTime fromUtc, DateTime? toUtc, DateTime asOfUtc) =>
        $"Not effective at {asOfUtc.ToString("O", CultureInfo.InvariantCulture)}: effective window is "
        + $"[{fromUtc.ToString("O", CultureInfo.InvariantCulture)}, "
        + $"{(toUtc.HasValue ? toUtc.Value.ToString("O", CultureInfo.InvariantCulture) : "open-ended")}).";

    /// <summary>
    /// Formats a decimal amount for display using invariant culture.
    /// </summary>
    /// <param name="amount">The numeric amount.</param>
    /// <returns>The formatted amount string.</returns>
    private static string FormatAmount(decimal amount) =>
        amount.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>
    /// Formats a fractional value as a percentage string for display.
    /// </summary>
    /// <param name="fraction">The fractional value (e.g. 0.15 for 15%).</param>
    /// <returns>The formatted percentage string.</returns>
    private static string FormatPercentage(decimal fraction) =>
        (fraction * 100).ToString("0.##", CultureInfo.InvariantCulture);
}
