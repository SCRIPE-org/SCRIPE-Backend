using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;

namespace Entitlements.Application.Tests;

/// <summary>
/// Unit tests for <see cref="OnboardingRecommendationScorer"/> — the pure, data-driven
/// scorer (score = scaleFit + priorityCoverage). No DB; edition + option catalog is
/// supplied directly. Verifies the three task-mandated cases:
///   • a small-team general signup lands on a low/self-service tier,
///   • a large healthcare + compliance signup lands on a high tier with a compliance reason,
///   • a contact-sales / Enterprise best-fit is surfaced but flagged non-self-service.
/// </summary>
public sealed class OnboardingRecommendationScorerTests
{
    private readonly OnboardingRecommendationScorer _sut = new();

    // ── Helpers to build synthetic catalog ────────────────────────────────────────

    private static PublicFeatureDto Feature(string name, string category = "General") =>
        new(
            Name: name,
            NameAr: null,
            Description: null,
            Category: category,
            ValueType: "Boolean",
            Value: "true",
            SortOrder: 0,
            DisplayLabelEn: name,
            DisplayLabelAr: null,
            IsMarketingOnly: false
        );

    private static PublicEditionDto Edition(
        string id,
        string name,
        int tier,
        string checkoutMode,
        params string[] featureNames
    ) =>
        new(
            Id: id,
            Name: name,
            Tagline: null,
            Tier: tier,
            CategoryKey: null,
            CategoryDisplayName: null,
            MonthlyPrice: tier == 0 ? 0m : tier * 20m,
            AnnualPrice: tier == 0 ? 0m : tier * 200m,
            Currency: "USD",
            PriceDisplay: checkoutMode == "contact-sales"
                ? "custom"
                : (tier == 0 ? "free" : "amount"),
            TrialDays: 14,
            Badge: null,
            TopFeatures: featureNames.Select(f => Feature(f)).ToList(),
            AllFeatures: featureNames.Select(f => Feature(f)).ToList(),
            CheckoutMode: checkoutMode,
            IsRecommended: false
        );

    private static ScoringOption Scale(string value, int signalWeight) =>
        new(value, value, signalWeight);

    private static ScoringOption Priority(string value, int signalWeight) =>
        new(value, value, signalWeight);

    /// <summary>A representative four-tier catalog (Free, Pro, Ultra, Enterprise/contact-sales).</summary>
    private static List<PublicEditionDto> FourTierCatalog() =>
        [
            Edition("free-id", "Free", tier: 0, "free", "Basic dashboards"),
            Edition(
                "pro-id",
                "Pro",
                tier: 1,
                "trial",
                "Advanced analytics",
                "Workflow automation",
                "Integrations"
            ),
            Edition(
                "ultra-id",
                "Ultra",
                tier: 2,
                "checkout",
                "Compliance and audit logs",
                "HIPAA compliance",
                "Audit logs",
                "SSO",
                "Interoperability HL7 FHIR",
                "Security access control"
            ),
            Edition(
                "ent-id",
                "Enterprise",
                tier: 3,
                "contact-sales",
                "Dedicated support SLA",
                "Multi entity consolidation",
                "Custom security",
                "Compliance and audit logs"
            ),
        ];

    // ── Case 1: small-team general → low / self-service tier ───────────────────────

    [Fact]
    public void Score_SmallGeneralTeam_RecommendsLowSelfServiceTier()
    {
        // Arrange — general, scale "2_10" (SignalWeight 10 → demand tier Pro), priority "growth"
        var input = new OnboardingScoringInput(
            BusinessType: "general",
            Scale: Scale("2_10", signalWeight: 10),
            Priorities: [Priority("growth", 10)],
            TopPriority: Priority("growth", 10),
            Editions: FourTierCatalog(),
            Lang: "en"
        );

        // Act
        var result = _sut.Score(input);

        // Assert — should NOT overshoot into Enterprise; stays self-service and low tier.
        result.IsSelfService.Should().BeTrue();
        result.Edition.Tier.Should().BeLessThanOrEqualTo(1);
        result.Edition.Name.Should().BeOneOf("Free", "Pro");
        result.Reasons.Should().NotBeEmpty();
    }

    [Fact]
    public void Score_Solo_DoesNotOvershootToEnterprise()
    {
        // Arrange — solo (SignalWeight 0 → demand tier Free)
        var input = new OnboardingScoringInput(
            BusinessType: "general",
            Scale: Scale("solo", signalWeight: 0),
            Priorities: [],
            TopPriority: null,
            Editions: FourTierCatalog(),
            Lang: "en"
        );

        // Act
        var result = _sut.Score(input);

        // Assert
        result.Edition.Tier.Should().Be(0);
        result.Edition.Name.Should().Be("Free");
        result.IsSelfService.Should().BeTrue();
    }

    // ── Case 2: large healthcare + compliance → high tier with compliance reason ───

    [Fact]
    public void Score_LargeHealthcareWithCompliance_RecommendsHighTierWithComplianceReason()
    {
        // Arrange — healthcare, beds_200_plus (SignalWeight 45 → demand tier Enterprise),
        // priorities: compliance_hipaa (top) + audit_logs.
        var input = new OnboardingScoringInput(
            BusinessType: "healthcare",
            Scale: Scale("beds_200_plus", signalWeight: 45),
            Priorities: [Priority("compliance_hipaa", 25), Priority("audit_logs", 20)],
            TopPriority: Priority("compliance_hipaa", 25),
            Editions: FourTierCatalog(),
            Lang: "en"
        );

        // Act
        var result = _sut.Score(input);

        // Assert — Ultra covers HIPAA + audit logs and is the strongest self-service fit.
        result.Edition.Tier.Should().BeGreaterThanOrEqualTo(2);
        // At least one reason references the user's compliance priority.
        result
            .Reasons.Should()
            .Contain(r => r.Key == "onboarding.recommendation.reason.covers" && r.Args != null);
    }

    // ── Case 3: contact-sales / Enterprise best-fit handled correctly ──────────────

    [Fact]
    public void Score_WhenEnterpriseIsBestFit_SurfacesItButFlaggedNonSelfService()
    {
        // Arrange — a catalog where the contact-sales Enterprise edition is the ONLY one
        // covering the user's dominant priorities, and demand tier is the top tier.
        var editions = new List<PublicEditionDto>
        {
            Edition("free-id", "Free", 0, "free", "Basic dashboards"),
            Edition("pro-id", "Pro", 1, "trial", "Advanced analytics"),
            Edition(
                "ent-id",
                "Enterprise",
                3,
                "contact-sales",
                "Multi entity consolidation",
                "Dedicated support SLA",
                "Custom security"
            ),
        };

        var input = new OnboardingScoringInput(
            BusinessType: "erp",
            Scale: Scale("5k_plus", signalWeight: 50),
            Priorities: [Priority("multi_entity", 35), Priority("dedicated_support", 25)],
            TopPriority: Priority("multi_entity", 35),
            Editions: editions,
            Lang: "en"
        );

        // Act
        var result = _sut.Score(input);

        // Assert — Enterprise wins on coverage + scale but stays non-self-service with a
        // contact-sales reason, so the frontend renders a contact-sales CTA (never auto-select).
        result.Edition.Name.Should().Be("Enterprise");
        result.IsSelfService.Should().BeFalse();
        result
            .Reasons.Should()
            .Contain(r => r.Key == "onboarding.recommendation.reason.contact_sales");
    }

    [Fact]
    public void Score_PrefersSelfServiceWhenItTiesOrBeatsContactSales()
    {
        // Arrange — Ultra (self-service) covers the same priorities as Enterprise, so we
        // should prefer the self-service edition rather than pushing contact-sales.
        var editions = new List<PublicEditionDto>
        {
            Edition("free-id", "Free", 0, "free", "Basic dashboards"),
            Edition(
                "ultra-id",
                "Ultra",
                2,
                "checkout",
                "Compliance and audit logs",
                "HIPAA compliance",
                "Audit logs"
            ),
            Edition(
                "ent-id",
                "Enterprise",
                3,
                "contact-sales",
                "Compliance and audit logs",
                "HIPAA compliance",
                "Audit logs"
            ),
        };

        var input = new OnboardingScoringInput(
            BusinessType: "healthcare",
            Scale: Scale("beds_50_200", signalWeight: 35), // demand tier Ultra (2)
            Priorities: [Priority("compliance_hipaa", 25), Priority("audit_logs", 20)],
            TopPriority: Priority("compliance_hipaa", 25),
            Editions: editions,
            Lang: "en"
        );

        // Act
        var result = _sut.Score(input);

        // Assert — Ultra (self-service) preferred; Enterprise would overshoot the demand tier.
        result.Edition.Name.Should().Be("Ultra");
        result.IsSelfService.Should().BeTrue();
    }

    // ── Guard ──────────────────────────────────────────────────────────────────────

    [Fact]
    public void Score_NoEditions_Throws()
    {
        var input = new OnboardingScoringInput(
            BusinessType: "general",
            Scale: null,
            Priorities: [],
            TopPriority: null,
            Editions: [],
            Lang: "en"
        );

        var act = () => _sut.Score(input);

        act.Should().Throw<ArgumentException>();
    }
}
