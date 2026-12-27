using CatalogPricing.Domain.PricingEngine;
using Core.Domain.Primitives;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Small shared fixtures for PricingEngine tests - plain static builder helpers, no mocking
/// framework, matching ConflictEngineTestFixtures.cs's own style for the sibling engine. Every
/// collaborator here is a real, pure value type; there is nothing to mock.
/// </summary>
internal static class PricingEngineTestFixtures
{
    public static readonly DateTime AsOf = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime FarPast = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime FarFuture = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static readonly TimeInterval OneHour = new(
        new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc)
    );

    public static readonly IReadOnlyList<CandidateAgreementRate> NoAgreementRates =
        Array.Empty<CandidateAgreementRate>();
    public static readonly IReadOnlyList<CandidatePricingRule> NoPricingRules =
        Array.Empty<CandidatePricingRule>();
    public static readonly IReadOnlyList<CandidatePriceBook> NoPriceBooks =
        Array.Empty<CandidatePriceBook>();
    public static readonly IReadOnlyList<CandidateDiscountRule> NoDiscounts =
        Array.Empty<CandidateDiscountRule>();

    public static PricingRequest Request(
        Guid offeringId,
        Guid contactId,
        int quantity = 1,
        string currency = "USD",
        DateTime? asOfUtc = null
    ) => new(offeringId, contactId, quantity, OneHour, currency, asOfUtc ?? AsOf);

    public static CandidateAgreementRate AgreementRate(
        Guid offeringId,
        Guid contactId,
        decimal unitPrice,
        string currency = "USD",
        DateTime? effectiveFromUtc = null,
        DateTime? effectiveToUtc = null,
        Guid? id = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            offeringId,
            contactId,
            unitPrice,
            currency,
            effectiveFromUtc ?? FarPast,
            effectiveToUtc
        );

    public static CandidatePricingRule PricingRule(
        Guid offeringId,
        decimal unitPrice,
        int priority = 0,
        bool conditionsMatched = true,
        string currency = "USD",
        DateTime? effectiveFromUtc = null,
        DateTime? effectiveToUtc = null,
        Guid? id = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            offeringId,
            priority,
            conditionsMatched,
            unitPrice,
            currency,
            effectiveFromUtc ?? FarPast,
            effectiveToUtc
        );

    public static CandidatePriceBook PriceBook(
        Guid offeringId,
        decimal unitPrice,
        int priority = 0,
        string currency = "USD",
        DateTime? effectiveFromUtc = null,
        DateTime? effectiveToUtc = null,
        Guid? id = null,
        Guid? versionId = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            versionId ?? Guid.NewGuid(),
            offeringId,
            priority,
            unitPrice,
            currency,
            effectiveFromUtc ?? FarPast,
            effectiveToUtc
        );

    public static CandidateDiscountRule PercentageDiscount(
        Guid offeringId,
        decimal fraction,
        int priority = 0,
        StackingPolicy stackingPolicy = StackingPolicy.Exclusive,
        bool conditionsMatched = true,
        DateTime? effectiveFromUtc = null,
        DateTime? effectiveToUtc = null,
        Guid? id = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            offeringId,
            priority,
            stackingPolicy,
            DiscountCalculationType.PercentageOff,
            fraction,
            conditionsMatched,
            effectiveFromUtc ?? FarPast,
            effectiveToUtc
        );

    public static CandidateDiscountRule AmountDiscount(
        Guid offeringId,
        decimal amount,
        string currency = "USD",
        int priority = 0,
        StackingPolicy stackingPolicy = StackingPolicy.Exclusive,
        bool conditionsMatched = true,
        DateTime? effectiveFromUtc = null,
        DateTime? effectiveToUtc = null,
        Guid? id = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            offeringId,
            priority,
            stackingPolicy,
            DiscountCalculationType.AmountOff,
            amount,
            conditionsMatched,
            effectiveFromUtc ?? FarPast,
            effectiveToUtc,
            currency
        );
}
