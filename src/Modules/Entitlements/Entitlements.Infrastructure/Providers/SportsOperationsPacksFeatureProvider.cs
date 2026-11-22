using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Sports Operations OS capability-pack feature provider.
///
/// Declares the Release 1 product packs owned by Entitlements (AGENTS.md §19):
///   - Venue                  — Facility Operations + Resource Scheduling &amp; Booking
///   - Academy                — Multi-Sport Academy Operations
///   - FootballIntelligence   — Football-specific coach intelligence pack
///
/// Each pack has an <c>*.Enabled</c> boolean gate plus numeric quotas
/// (-1 = unlimited, 0 = none). Product modules (2B/2C/2D) enforce these
/// server-side via the feature-gate / quota pipeline; this provider only
/// declares the catalog. Packs default to disabled so a tenant activates a
/// product deliberately through its edition/subscription — there is no rigid
/// TenantType enum (AGENTS.md §3.1).
///
/// Registered as a separate IModuleFeatureProvider so the pack catalog is
/// isolated from the Entitlements.* platform features.
/// </summary>
public sealed class SportsOperationsPacksFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "SportsOperationsPacks";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ── Academy pack ────────────────────────────────────────────────
            new(
                "Academy.Enabled",
                "Academy Pack",
                "باقة الأكاديمية",
                "Enable the Multi-Sport Academy product: athletes, programs, enrollment, groups, sessions, attendance.",
                "تفعيل منتج الأكاديمية متعددة الرياضات: الرياضيون والبرامج والتسجيل والمجموعات والحصص والحضور.",
                "Boolean",
                "false",
                "Packs",
                1100
            ),
            new(
                "Academy.MaxAthletes",
                "Max Athletes",
                "الحد الأقصى للرياضيين",
                "Maximum athletes per tenant (-1 = unlimited, 0 = none).",
                "الحد الأقصى للرياضيين لكل مستأجر (-1 = غير محدود، 0 = لا شيء).",
                "Numeric",
                "0",
                "Packs",
                1101
            ),
            new(
                "Academy.MaxPrograms",
                "Max Programs",
                "الحد الأقصى للبرامج",
                "Maximum programs per tenant (-1 = unlimited, 0 = none).",
                "الحد الأقصى للبرامج لكل مستأجر (-1 = غير محدود، 0 = لا شيء).",
                "Numeric",
                "0",
                "Packs",
                1102
            ),
            new(
                "Academy.MaxTrainingGroups",
                "Max Training Groups",
                "الحد الأقصى لمجموعات التدريب",
                "Maximum training groups per tenant (-1 = unlimited, 0 = none).",
                "الحد الأقصى لمجموعات التدريب لكل مستأجر (-1 = غير محدود، 0 = لا شيء).",
                "Numeric",
                "0",
                "Packs",
                1103
            ),
            // ── Football Intelligence pack ──────────────────────────────────
            new(
                "FootballIntelligence.Enabled",
                "Football Intelligence Pack",
                "باقة الذكاء الكروي",
                "Enable the Football Intelligence product: positions, formations, evaluations, trials, development.",
                "تفعيل منتج الذكاء الكروي: المراكز والتشكيلات والتقييمات والاختبارات والتطوير.",
                "Boolean",
                "false",
                "Packs",
                1200
            ),
            new(
                "FootballIntelligence.MaxEvaluationTemplates",
                "Max Evaluation Templates",
                "الحد الأقصى لقوالب التقييم",
                "Maximum football evaluation templates per tenant (-1 = unlimited, 0 = none).",
                "الحد الأقصى لقوالب تقييم كرة القدم لكل مستأجر (-1 = غير محدود، 0 = لا شيء).",
                "Numeric",
                "0",
                "Packs",
                1201
            ),
            new(
                "FootballIntelligence.MaxActivePositionTrials",
                "Max Active Position Trials",
                "الحد الأقصى لاختبارات المراكز النشطة",
                "Maximum concurrently active position trials per tenant (-1 = unlimited, 0 = none).",
                "الحد الأقصى لاختبارات المراكز النشطة في آن واحد لكل مستأجر (-1 = غير محدود، 0 = لا شيء).",
                "Numeric",
                "0",
                "Packs",
                1202
            ),
        ];
}
