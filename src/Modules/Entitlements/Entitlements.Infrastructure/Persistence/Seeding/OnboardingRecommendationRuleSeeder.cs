
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Intelligence Engine recommendation rules on application startup.
/// Safe to run multiple times (idempotent).
///
/// Upsert strategy: rules are identified by stable Name slug + IsSystem.
/// On update: all mutable fields are overwritten.
/// On insert: a new rule is created.
///
/// NOTE: RecommendedEditionId is intentionally NOT set here — edition IDs are
/// environment-specific encrypted values; use RecommendedTierLevel instead.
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

        int created = 0, updated = 0;

        // ── Rule 1: solo users → Free ─────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "solo-free",
            conditionJson: """{"team_size":"solo"}""",
            recommendedTierLevel: 0,
            scoreBonus: 50,
            priority: 10,
            reasonEn: "Solo users get everything they need with our Free plan — no card required.",
            reasonAr: "المستخدمون المنفردون يحصلون على كل ما يحتاجونه مع خطة مجانية — بدون بطاقة.",
            created, updated);

        // ── Rule 2: small team → Pro ──────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "small-team-pro",
            conditionJson: """{"team_size":"small"}""",
            recommendedTierLevel: 1,
            scoreBonus: 40,
            priority: 10,
            reasonEn: "The Pro plan covers small teams with generous quotas and all core features.",
            reasonAr: "تغطي خطة برو الفرق الصغيرة بحصص سخية وجميع الميزات الأساسية.",
            created, updated);

        // ── Rule 3: medium team → Pro ─────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "medium-team-pro",
            conditionJson: """{"team_size":"medium"}""",
            recommendedTierLevel: 1,
            scoreBonus: 30,
            priority: 9,
            reasonEn: "Teams of 11–50 scale well on Pro — most features included.",
            reasonAr: "فرق من ١١ إلى ٥٠ تنمو بشكل جيد مع برو — معظم الميزات مدرجة.",
            created, updated);

        // ── Rule 4: large team → Ultra ────────────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "large-team-ultra",
            conditionJson: """{"team_size":"large"}""",
            recommendedTierLevel: 2,
            scoreBonus: 50,
            priority: 10,
            reasonEn: "Teams of 51–200 benefit from Ultra's unlimited quotas and advanced security.",
            reasonAr: "الفرق من ٥١ إلى ٢٠٠ تستفيد من حصص الترا غير المحدودة والأمان المتقدم.",
            created, updated);

        // ── Rule 5: enterprise team → Enterprise ──────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "enterprise-team-enterprise",
            conditionJson: """{"team_size":"enterprise"}""",
            recommendedTierLevel: 3,
            scoreBonus: 80,
            priority: 10,
            reasonEn: "For 200+ people, our Enterprise plan offers custom SLAs, dedicated support, and full control.",
            reasonAr: "لأكثر من ٢٠٠ شخص، تقدم خطة المؤسسات اتفاقيات SLA مخصصة ودعماً مخصصاً وتحكماً كاملاً.",
            created, updated);

        // ── Rule 6: compliance/security priority → Ultra ──────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "compliance-priority-ultra",
            conditionJson: """{"priorities":["compliance","security"]}""",
            recommendedTierLevel: 2,
            scoreBonus: 60,
            priority: 8,
            reasonEn: "Compliance and security needs are fully covered by Ultra's audit logs, RBAC, and data residency.",
            reasonAr: "احتياجات الامتثال والأمان مشمولة بالكامل في الترا من خلال سجلات التدقيق والصلاحيات وإقامة البيانات.",
            created, updated);

        // ── Rule 7: solo + compliance → Pro ──────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "compliance-small-team-pro",
            conditionJson: """{"team_size":"solo","priorities":["compliance"]}""",
            recommendedTierLevel: 1,
            scoreBonus: 20,
            priority: 7,
            reasonEn: "Even solo users with compliance needs will find Pro's audit and permission tools sufficient.",
            reasonAr: "حتى المستخدمون المنفردون ذوو متطلبات الامتثال سيجدون أدوات برو كافية.",
            created, updated);

        // ── Rule 8: analytics priority → Pro ─────────────────────────────────
        (created, updated) = await UpsertRuleAsync(ruleRepo, unitOfWork,
            name: "analytics-priority-pro",
            conditionJson: """{"priorities":["analytics"]}""",
            recommendedTierLevel: 1,
            scoreBonus: 25,
            priority: 6,
            reasonEn: "Pro unlocks custom reports and real-time dashboards for data-driven teams.",
            reasonAr: "برو يفتح التقارير المخصصة ولوحات البيانات الفورية للفرق المعتمدة على البيانات.",
            created, updated);

        logger.LogInformation(
            "OnboardingRecommendationRuleSeeder: complete — {Created} created, {Updated} updated.",
            created, updated);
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
        int updated)
    {
        var items = await ruleRepo.FindAsync(r => r.Name == name && r.IsSystem);
        var existing = items.FirstOrDefault();

        if (existing is not null)
        {
            // Update mutable fields (never change Name or Id)
            existing.ConditionJson = conditionJson;
            existing.RecommendedTierLevel = recommendedTierLevel;
            existing.RecommendedEditionId = null;   // never pin in seeders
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
            EditionCategoryId = null,   // global
            ConditionJson = conditionJson,
            RecommendedTierLevel = recommendedTierLevel,
            RecommendedEditionId = null,    // never pin in seeders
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
}
