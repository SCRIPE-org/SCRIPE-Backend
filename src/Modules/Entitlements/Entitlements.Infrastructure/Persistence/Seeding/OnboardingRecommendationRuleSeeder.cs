using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the admin-manageable Intelligence Engine recommendation rules on application startup.
/// Safe to run multiple times (idempotent).
///
/// As of the signup redesign (task B5) the primary recommendation path is the data-driven
/// <c>OnboardingRecommendationScorer</c> (score = scaleFit + priorityCoverage, reading the
/// seeded option SignalWeights + edition features). These rules remain as an admin-editable
/// catalog and are realigned here to the NEW question keys so nothing references the retired
/// <c>team_size</c> / <c>priorities</c> keys:
///   • scale_{vertical}      values: general(solo,2_10,11_50,51_200,200_plus),
///                                    erp(lt_100,100_1k,1k_5k,5k_plus),
///                                    healthcare(clinic,beds_lt_50,beds_50_200,beds_200_plus,network),
///                                    sports(single_venue,single_academy,multi_venue,multi_academy,league_federation)
///   • priorities_{vertical} values: the per-vertical priority slugs seeded in OnboardingQuestionSeeder
///
/// Upsert strategy: rules are identified by stable Name slug + IsSystem; mutable fields are
/// overwritten on update. RecommendedEditionId is intentionally NOT set — edition IDs are
/// environment-specific encrypted values; use RecommendedTierLevel instead.
///
/// On first run this also deactivates the obsolete pre-redesign system rules that referenced
/// the old team_size / priorities keys.
/// </summary>
public static class OnboardingRecommendationRuleSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var ruleRepo = scope.ServiceProvider.GetRequiredService<IRecommendationRuleRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("OnboardingRecommendationRuleSeeder");

        int created = 0,
            updated = 0;

        // ═══════════════════════════════════════════════════════════════════════
        //  Scale → tier rules (per vertical, using scale_{vertical} keys)
        // ═══════════════════════════════════════════════════════════════════════

        // ── General ──────────────────────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "general-solo-free",
            conditionJson: """{"scale_general":"solo"}""",
            recommendedTierLevel: 0,
            scoreBonus: 50,
            priority: 10,
            reasonEn: "Solo users get everything they need on the Free plan — no card required.",
            reasonAr: "المستخدمون المنفردون يحصلون على كل ما يحتاجونه مع الخطة المجانية — بدون بطاقة.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "general-small-pro",
            conditionJson: """{"scale_general":["2_10","11_50"]}""",
            recommendedTierLevel: 1,
            scoreBonus: 40,
            priority: 10,
            reasonEn: "Small and growing teams scale well on Pro — all core features included.",
            reasonAr: "الفرق الصغيرة والمتنامية تعمل بشكل جيد مع برو — جميع الميزات الأساسية مشمولة.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "general-large-ultra",
            conditionJson: """{"scale_general":"51_200"}""",
            recommendedTierLevel: 2,
            scoreBonus: 50,
            priority: 10,
            reasonEn: "Teams of 51–200 benefit from Ultra's higher quotas and advanced security.",
            reasonAr: "الفرق من ٥١ إلى ٢٠٠ تستفيد من حصص الترا الأعلى والأمان المتقدم.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "general-enterprise",
            conditionJson: """{"scale_general":"200_plus"}""",
            recommendedTierLevel: 3,
            scoreBonus: 80,
            priority: 10,
            reasonEn: "For 200+ people, Enterprise offers custom SLAs, dedicated support, and full control.",
            reasonAr: "لأكثر من ٢٠٠ شخص، تقدّم خطة المؤسسات اتفاقيات مستوى خدمة مخصصة ودعماً مخصصاً وتحكماً كاملاً.",
            created,
            updated
        );

        // ── ERP ──────────────────────────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "erp-small-pro",
            conditionJson: """{"scale_erp":"lt_100"}""",
            recommendedTierLevel: 1,
            scoreBonus: 40,
            priority: 10,
            reasonEn: "Single-site operations under 100 staff run comfortably on Pro.",
            reasonAr: "العمليات أحادية الموقع بأقل من ١٠٠ موظف تعمل بسلاسة مع برو.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "erp-mid-ultra",
            conditionJson: """{"scale_erp":["100_1k","1k_5k"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 55,
            priority: 10,
            reasonEn: "Multi-site operations need Ultra's higher quotas and consolidation features.",
            reasonAr: "العمليات متعددة المواقع تحتاج إلى حصص الترا الأعلى وميزات التوحيد.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "erp-large-enterprise",
            conditionJson: """{"scale_erp":"5k_plus"}""",
            recommendedTierLevel: 3,
            scoreBonus: 85,
            priority: 10,
            reasonEn: "Multi-entity groups of 5,000+ staff are best served by Enterprise.",
            reasonAr: "المجموعات متعددة الكيانات بأكثر من ٥٬٠٠٠ موظف تُخدَم على أفضل وجه بخطة المؤسسات.",
            created,
            updated
        );

        // ── Healthcare ─────────────────────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "healthcare-clinic-pro",
            conditionJson: """{"scale_healthcare":["clinic","beds_lt_50"]}""",
            recommendedTierLevel: 1,
            scoreBonus: 40,
            priority: 10,
            reasonEn: "Single clinics and small practices have everything they need on Pro.",
            reasonAr: "العيادات الفردية والمنشآت الصغيرة تجد كل ما تحتاجه في برو.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "healthcare-mid-ultra",
            conditionJson: """{"scale_healthcare":["beds_50_200","beds_200_plus"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 55,
            priority: 10,
            reasonEn: "Larger practices benefit from Ultra's capacity and compliance tooling.",
            reasonAr: "المنشآت الأكبر تستفيد من سعة الترا وأدوات الامتثال.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "healthcare-network-enterprise",
            conditionJson: """{"scale_healthcare":"network"}""",
            recommendedTierLevel: 3,
            scoreBonus: 85,
            priority: 10,
            reasonEn: "Multi-site networks need Enterprise for centralized control and custom SLAs.",
            reasonAr: "الشبكات متعددة المواقع تحتاج إلى خطة المؤسسات للتحكم المركزي واتفاقيات مستوى الخدمة المخصصة.",
            created,
            updated
        );

        // ── Sports ───────────────────────────────────────────────────────────
        // Free carries zero Venue/Academy/FootballIntelligence capability (see
        // EditionSeeder's Free tier) — every sports scale answer points to a paid tier
        // that actually turns the module on, unlike General's solo→Free rule.
        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "sports-single-venue-pro",
            conditionJson: """{"scale_sports":["single_venue","single_academy"]}""",
            recommendedTierLevel: 1,
            scoreBonus: 40,
            priority: 10,
            reasonEn: "A single facility or academy runs comfortably on Pro — booking, athletes, and evaluations all included.",
            reasonAr: "منشأة أو أكاديمية واحدة تعمل بسلاسة مع برو — الحجز والرياضيون والتقييمات مشمولة بالكامل.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "sports-multi-venue-ultra",
            conditionJson: """{"scale_sports":["multi_venue","multi_academy"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 55,
            priority: 10,
            reasonEn: "Multiple venues or programs need Ultra's unlimited facilities, athletes, and evaluation templates.",
            reasonAr: "المنشآت أو البرامج المتعددة تحتاج إلى منشآت ورياضيين وقوالب تقييم غير محدودة في الترا.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "sports-federation-enterprise",
            conditionJson: """{"scale_sports":"league_federation"}""",
            recommendedTierLevel: 3,
            scoreBonus: 85,
            priority: 10,
            reasonEn: "Leagues and federations spanning multiple clubs are best served by Enterprise.",
            reasonAr: "الدوريات والاتحادات التي تضم أندية متعددة تُخدَم على أفضل وجه بخطة المؤسسات.",
            created,
            updated
        );

        // ═══════════════════════════════════════════════════════════════════════
        //  Priority → tier rules (per vertical, using priorities_{vertical} keys)
        // ═══════════════════════════════════════════════════════════════════════

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "general-security-ultra",
            conditionJson: """{"priorities_general":["security","sso","support_sla"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 45,
            priority: 8,
            reasonEn: "Security, SSO, and SLA needs are covered by Ultra's access controls and priority support.",
            reasonAr: "احتياجات الأمان والدخول الموحّد واتفاقية الخدمة مغطّاة بضوابط وصول الترا والدعم ذي الأولوية.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "erp-compliance-ultra",
            conditionJson: """{"priorities_erp":["compliance","multi_entity","dedicated_support"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 50,
            priority: 8,
            reasonEn: "Compliance, multi-entity consolidation, and dedicated support point to Ultra or above.",
            reasonAr: "الامتثال وتوحيد الكيانات المتعددة والدعم المخصّص تشير إلى الترا أو أعلى.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "healthcare-compliance-ultra",
            conditionJson: """{"priorities_healthcare":["compliance_hipaa","audit_logs","interoperability","dedicated_sla"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 60,
            priority: 8,
            reasonEn: "HIPAA compliance, audit logs, and interoperability are fully covered from Ultra upward.",
            reasonAr: "امتثال HIPAA وسجلات التدقيق وقابلية التشغيل البيني مغطّاة بالكامل من الترا فما فوق.",
            created,
            updated
        );

        (created, updated) = await UpsertRuleAsync(
            ruleRepo,
            unitOfWork,
            name: "sports-intelligence-ultra",
            conditionJson: """{"priorities_sports":["match_intelligence","multi_venue_ops","dedicated_support"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 50,
            priority: 8,
            reasonEn: "Match intelligence, multi-venue operations, and dedicated support point to Ultra or above.",
            reasonAr: "ذكاء المباريات وإدارة المنشآت المتعددة والدعم المخصّص تشير إلى الترا أو أعلى.",
            created,
            updated
        );

        // ═══════════════════════════════════════════════════════════════════════
        //  Deactivate obsolete pre-redesign rules (old team_size / priorities keys)
        // ═══════════════════════════════════════════════════════════════════════
        var deactivated = await DeactivateObsoleteRulesAsync(
            ruleRepo,
            unitOfWork,
            logger,
            "solo-free",
            "small-team-pro",
            "medium-team-pro",
            "large-team-ultra",
            "enterprise-team-enterprise",
            "compliance-priority-ultra",
            "compliance-small-team-pro",
            "analytics-priority-pro"
        );

        logger.LogInformation(
            "OnboardingRecommendationRuleSeeder: complete — {Created} created, {Updated} updated, {Deactivated} obsolete rules deactivated.",
            created,
            updated,
            deactivated
        );
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private static async Task<(int Created, int Updated)> UpsertRuleAsync(
        IRecommendationRuleRepository ruleRepo,
        IEntitlementsUnitOfWork unitOfWork,
        string name,
        string conditionJson,
        int? recommendedTierLevel,
        int scoreBonus,
        int priority,
        string reasonEn,
        string reasonAr,
        int created,
        int updated
    )
    {
        var items = await ruleRepo.FindAsync(r => r.Name == name && r.IsSystem);
        var existing = items.FirstOrDefault();

        if (existing is not null)
        {
            // Update mutable fields (never change Name or Id)
            existing.ConditionJson = conditionJson;
            existing.RecommendedTierLevel = recommendedTierLevel;
            existing.RecommendedEditionId = null; // never pin in seeders
            existing.ScoreBonus = scoreBonus;
            existing.Priority = priority;
            existing.ReasonEn = reasonEn;
            existing.ReasonAr = reasonAr;
            existing.IsSystem = true;
            existing.IsActive = true;
            ruleRepo.Update(existing);
            await unitOfWork.SaveChangesAsync();
            return (created, updated + 1);
        }

        var rule = new RecommendationRule
        {
            Id = Guid.NewGuid(),
            Name = name,
            EditionCategoryId = null, // global
            ConditionJson = conditionJson,
            RecommendedTierLevel = recommendedTierLevel,
            RecommendedEditionId = null, // never pin in seeders
            ScoreBonus = scoreBonus,
            Priority = priority,
            ReasonEn = reasonEn,
            ReasonAr = reasonAr,
            IsSystem = true,
            IsActive = true,
        };

        await ruleRepo.AddAsync(rule);
        await unitOfWork.SaveChangesAsync();
        return (created + 1, updated);
    }

    /// <summary>
    /// Deactivates obsolete system rules by Name (soft — IsActive=false, no hard delete) so
    /// rules referencing the retired team_size / priorities keys never participate in scoring.
    /// </summary>
    private static async Task<int> DeactivateObsoleteRulesAsync(
        IRecommendationRuleRepository ruleRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger logger,
        params string[] obsoleteNames
    )
    {
        int deactivated = 0;

        foreach (var name in obsoleteNames)
        {
            var items = await ruleRepo.FindAsync(r => r.Name == name && r.IsSystem);
            var rule = items.FirstOrDefault();
            if (rule is null || !rule.IsActive)
                continue;

            rule.IsActive = false;
            ruleRepo.Update(rule);
            await unitOfWork.SaveChangesAsync();
            deactivated++;
            logger.LogInformation(
                "OnboardingRecommendationRuleSeeder: deactivated obsolete system rule '{Name}' (Id={Id}).",
                name,
                rule.Id
            );
        }

        return deactivated;
    }
}
