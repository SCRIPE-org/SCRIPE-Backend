// FILE-EXCEPTION: file length

using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the adaptive onboarding graph used by the Intelligence Engine signup flow:
///   Q1 industry (business_type) → Q2 themed scale (per-vertical) → Q3 priorities
///   (per-vertical, MultiSelect) whose options react to the chosen scale via
///   option-level visibility conditions.
///
/// Safe to run multiple times (idempotent).
///
/// Upsert strategy:
///   - Questions identified by stable Key + IsSystem. Scalar fields overwritten on update.
///   - Options upserted by Value slug (within the question); existing option records
///     updated in-place, new ones inserted. Seeded options never auto-deleted.
///   - Option conditions upserted by (option, DependsOnQuestionKey); updated in place,
///     inserted if new. Conditions NOT present in the seed spec for a seeded option are
///     deactivated (IsActive=false) so removing a condition in code takes effect.
///   - All seeded rows are IsSystem=true, IsActive=true.
///
/// Q1 answer-option Values equal the EditionCategory Name slugs (general | erp | healthcare | sports)
/// so the plan picker can pre-filter by vertical. Per-vertical questions also carry the
/// matching EditionCategoryId for data hygiene.
///
/// On first run this also deactivates the obsolete pre-redesign system questions
/// (team_size, priorities) so the shallow 2-question flow no longer appears.
/// </summary>
public static class OnboardingQuestionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var questionRepo =
            scope.ServiceProvider.GetRequiredService<IOnboardingQuestionRepository>();
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("OnboardingQuestionSeeder");

        int created = 0,
            updated = 0;

        // ── Resolve EditionCategory ids (slugs: general | erp | healthcare | sports) ─────
        var generalCat = await categoryRepo.GetByNameAsync("general");
        var erpCat = await categoryRepo.GetByNameAsync("erp");
        var healthcareCat = await categoryRepo.GetByNameAsync("healthcare");
        var sportsCat = await categoryRepo.GetByNameAsync("sports");

        // ═══════════════════════════════════════════════════════════════════════
        //  Q1 — business_type (global / industry router)
        // ═══════════════════════════════════════════════════════════════════════
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "business_type",
            editionCategoryId: null,
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 10,
            dependsOnQuestionKey: null,
            dependsOnAnswerValue: null,
            labelEn: "What kind of organization are you setting up?",
            labelAr: "ما نوع المؤسسة التي تقوم بإعدادها؟",
            hintEn: "We'll tailor everything — questions, plans, and recommendations — to your world.",
            hintAr: "سنخصّص كل شيء — الأسئلة والخطط والتوصيات — بما يناسب مجالك.",
            iconKey: "layers",
            options: new[]
            {
                // Sorted first — sports is the flagship vertical (Venue, Academy, Football
                // Intelligence), not an add-on behind a generic-business question.
                new OptionDef(
                    "sports",
                    "Sports — academy, club, or venue",
                    "رياضة — أكاديمية أو نادٍ أو منشأة",
                    null,
                    null,
                    "trophy",
                    5,
                    0
                ),
                new OptionDef(
                    "general",
                    "General business",
                    "أعمال عامة",
                    null,
                    null,
                    "briefcase",
                    10,
                    0
                ),
                new OptionDef(
                    "erp",
                    "ERP & operations",
                    "تخطيط الموارد والعمليات",
                    null,
                    null,
                    "factory",
                    20,
                    0
                ),
            },
            isActive: true,
            created,
            updated
        );

        // ═══════════════════════════════════════════════════════════════════════
        //  Q2 — themed scale (one per vertical, branches on business_type)
        // ═══════════════════════════════════════════════════════════════════════

        // Q2 general — team size
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "scale_general",
            editionCategoryId: generalCat?.Id,
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 20,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "general",
            labelEn: "How big is your team?",
            labelAr: "ما حجم فريقك؟",
            hintEn: null,
            hintAr: null,
            iconKey: "users",
            options: new[]
            {
                new OptionDef("solo", "Just me", "أنا فقط", null, null, "user", 10, 0),
                new OptionDef("2_10", "2–10 people", "٢–١٠ أشخاص", null, null, "users", 20, 10),
                new OptionDef(
                    "11_50",
                    "11–50 people",
                    "١١–٥٠ شخصاً",
                    null,
                    null,
                    "users-round",
                    30,
                    20
                ),
                new OptionDef(
                    "51_200",
                    "51–200 people",
                    "٥١–٢٠٠ شخص",
                    null,
                    null,
                    "building-2",
                    40,
                    30
                ),
                new OptionDef(
                    "200_plus",
                    "200+ people",
                    "٢٠٠+ شخص",
                    null,
                    null,
                    "landmark",
                    50,
                    50
                ),
            },
            isActive: true,
            created,
            updated
        );

        // Q2 erp — workforce size
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "scale_erp",
            editionCategoryId: erpCat?.Id,
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 20,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "erp",
            labelEn: "What's your workforce size?",
            labelAr: "ما حجم القوى العاملة لديك؟",
            hintEn: null,
            hintAr: null,
            iconKey: "factory",
            options: new[]
            {
                new OptionDef(
                    "lt_100",
                    "Under 100 staff",
                    "أقل من ١٠٠ موظف",
                    "Single site",
                    "موقع واحد",
                    "user",
                    10,
                    10
                ),
                new OptionDef(
                    "100_1k",
                    "100–1,000 staff",
                    "١٠٠–١٬٠٠٠ موظف",
                    "One or a few sites",
                    "موقع واحد أو عدة مواقع",
                    "building",
                    20,
                    20
                ),
                new OptionDef(
                    "1k_5k",
                    "1,000–5,000 staff",
                    "١٬٠٠٠–٥٬٠٠٠ موظف",
                    "Multiple sites",
                    "مواقع متعددة",
                    "building-2",
                    30,
                    35
                ),
                new OptionDef(
                    "5k_plus",
                    "5,000+ staff",
                    "٥٬٠٠٠+ موظف",
                    "Multi-entity group",
                    "مجموعة متعددة الكيانات",
                    "landmark",
                    40,
                    50
                ),
            },
            isActive: true,
            created,
            updated
        );

        // Q2 healthcare — practice size
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "scale_healthcare",
            editionCategoryId: healthcareCat?.Id,
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 20,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "healthcare",
            labelEn: "How large is your practice?",
            labelAr: "ما حجم منشأتك الطبية؟",
            hintEn: null,
            hintAr: null,
            iconKey: "heart-pulse",
            options: new[]
            {
                new OptionDef(
                    "clinic",
                    "Single clinic",
                    "عيادة واحدة",
                    null,
                    null,
                    "stethoscope",
                    10,
                    10
                ),
                new OptionDef(
                    "beds_lt_50",
                    "Under 50 beds",
                    "أقل من ٥٠ سريراً",
                    null,
                    null,
                    "bed",
                    20,
                    20
                ),
                new OptionDef(
                    "beds_50_200",
                    "50–200 beds",
                    "٥٠–٢٠٠ سرير",
                    null,
                    null,
                    "building",
                    30,
                    35
                ),
                new OptionDef(
                    "beds_200_plus",
                    "200+ beds",
                    "٢٠٠+ سرير",
                    null,
                    null,
                    "building-2",
                    40,
                    45
                ),
                new OptionDef(
                    "network",
                    "Multi-site network",
                    "شبكة متعددة المواقع",
                    null,
                    null,
                    "network",
                    50,
                    55
                ),
            },
            isActive: false,
            created,
            updated
        );

        // Q2 sports — operation size
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "scale_sports",
            editionCategoryId: sportsCat?.Id,
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 20,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "sports",
            labelEn: "How big is your operation?",
            labelAr: "ما حجم عملياتك؟",
            hintEn: null,
            hintAr: null,
            iconKey: "trophy",
            options: new[]
            {
                new OptionDef(
                    "single_venue",
                    "Single facility",
                    "منشأة واحدة",
                    "One court, pitch, or venue",
                    "ملعب أو منشأة واحدة",
                    "map-pin",
                    10,
                    10
                ),
                new OptionDef(
                    "single_academy",
                    "Single academy or club",
                    "أكاديمية أو نادٍ واحد",
                    "One squad or program",
                    "فريق أو برنامج واحد",
                    "users",
                    20,
                    15
                ),
                new OptionDef(
                    "multi_venue",
                    "Multiple venues",
                    "منشآت متعددة",
                    "A handful of facilities",
                    "عدد من المنشآت",
                    "building-2",
                    30,
                    30
                ),
                new OptionDef(
                    "multi_academy",
                    "Multi-program academy",
                    "أكاديمية متعددة البرامج",
                    "Several sports, several squads",
                    "عدة رياضات وعدة فرق",
                    "layers",
                    40,
                    35
                ),
                new OptionDef(
                    "league_federation",
                    "League or federation",
                    "دوري أو اتحاد",
                    "Multiple clubs or member organizations",
                    "أندية أو مؤسسات أعضاء متعددة",
                    "landmark",
                    50,
                    55
                ),
            },
            isActive: true,
            created,
            updated
        );

        // ═══════════════════════════════════════════════════════════════════════
        //  Q3 — priorities (per vertical, MultiSelect, scale-conditioned options)
        // ═══════════════════════════════════════════════════════════════════════

        const string prioritiesHintEn = "Choose at least 3. Your first pick is your top priority.";
        const string prioritiesHintAr = "اختر ٣ على الأقل. أول اختيار يُحتسب كأولويتك القصوى.";

        // Q3 general
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "priorities_general",
            editionCategoryId: generalCat?.Id,
            questionType: QuestionType.MultiSelect,
            minSelections: 3,
            maxSelections: 0,
            isRequired: true,
            sortOrder: 30,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "general",
            labelEn: "What matters most right now?",
            labelAr: "ما الأهم بالنسبة لك الآن؟",
            hintEn: prioritiesHintEn,
            hintAr: prioritiesHintAr,
            iconKey: "target",
            options: new[]
            {
                new OptionDef(
                    "growth",
                    "Growing fast",
                    "النمو السريع",
                    null,
                    null,
                    "trending-up",
                    10,
                    10
                ),
                new OptionDef(
                    "automation",
                    "Workflow automation",
                    "أتمتة سير العمل",
                    null,
                    null,
                    "zap",
                    20,
                    10
                ),
                new OptionDef(
                    "analytics",
                    "Advanced analytics",
                    "التحليلات المتقدمة",
                    null,
                    null,
                    "bar-chart-2",
                    30,
                    15
                ),
                new OptionDef(
                    "integrations",
                    "Integrations & API",
                    "التكاملات وواجهة API",
                    null,
                    null,
                    "plug",
                    40,
                    10
                ),
                new OptionDef(
                    "collaboration",
                    "Team collaboration",
                    "تعاون الفريق",
                    null,
                    null,
                    "users",
                    50,
                    5
                ),
                new OptionDef(
                    "security",
                    "Security & access control",
                    "الأمان والتحكم بالوصول",
                    null,
                    null,
                    "shield",
                    60,
                    15
                ),
                new OptionDef(
                    "sso",
                    "SSO & SAML",
                    "الدخول الموحّد وSAML",
                    null,
                    null,
                    "lock",
                    70,
                    25,
                    relevanceBoost: 10,
                    conditions: new[]
                    {
                        new ConditionDef("scale_general", new[] { "11_50", "51_200", "200_plus" }),
                    }
                ),
                new OptionDef(
                    "support_sla",
                    "Priority support & SLA",
                    "دعم وأولوية واتفاقية مستوى الخدمة",
                    null,
                    null,
                    "headphones",
                    80,
                    20,
                    relevanceBoost: 10,
                    conditions: new[]
                    {
                        new ConditionDef("scale_general", new[] { "51_200", "200_plus" }),
                    }
                ),
            },
            isActive: true,
            created,
            updated
        );

        // Q3 erp
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "priorities_erp",
            editionCategoryId: erpCat?.Id,
            questionType: QuestionType.MultiSelect,
            minSelections: 3,
            maxSelections: 0,
            isRequired: true,
            sortOrder: 30,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "erp",
            labelEn: "What matters most right now?",
            labelAr: "ما الأهم بالنسبة لك الآن؟",
            hintEn: prioritiesHintEn,
            hintAr: prioritiesHintAr,
            iconKey: "target",
            options: new[]
            {
                new OptionDef(
                    "inventory",
                    "Inventory & supply chain",
                    "المخزون وسلسلة التوريد",
                    null,
                    null,
                    "package",
                    10,
                    10
                ),
                new OptionDef(
                    "manufacturing",
                    "Manufacturing & production",
                    "التصنيع والإنتاج",
                    null,
                    null,
                    "factory",
                    20,
                    15
                ),
                new OptionDef(
                    "procurement",
                    "Procurement",
                    "المشتريات",
                    null,
                    null,
                    "shopping-cart",
                    30,
                    10
                ),
                new OptionDef(
                    "financials",
                    "Financials & accounting",
                    "الماليات والمحاسبة",
                    null,
                    null,
                    "receipt",
                    40,
                    10
                ),
                new OptionDef(
                    "integrations",
                    "Integrations & API",
                    "التكاملات وواجهة API",
                    null,
                    null,
                    "plug",
                    50,
                    10
                ),
                new OptionDef(
                    "analytics",
                    "Advanced analytics",
                    "التحليلات المتقدمة",
                    null,
                    null,
                    "bar-chart-2",
                    60,
                    15
                ),
                new OptionDef(
                    "compliance",
                    "Compliance & audit",
                    "الامتثال والتدقيق",
                    null,
                    null,
                    "shield",
                    70,
                    20
                ),
                new OptionDef(
                    "multi_entity",
                    "Multi-entity consolidation",
                    "توحيد الكيانات المتعددة",
                    null,
                    null,
                    "network",
                    80,
                    35,
                    relevanceBoost: 15,
                    conditions: new[]
                    {
                        new ConditionDef("scale_erp", new[] { "1k_5k", "5k_plus" }),
                    }
                ),
                new OptionDef(
                    "dedicated_support",
                    "Dedicated support & SLA",
                    "دعم مخصّص واتفاقية مستوى الخدمة",
                    null,
                    null,
                    "headphones",
                    90,
                    25,
                    relevanceBoost: 10,
                    conditions: new[]
                    {
                        new ConditionDef("scale_erp", new[] { "1k_5k", "5k_plus" }),
                    }
                ),
            },
            isActive: true,
            created,
            updated
        );

        // Q3 healthcare
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "priorities_healthcare",
            editionCategoryId: healthcareCat?.Id,
            questionType: QuestionType.MultiSelect,
            minSelections: 3,
            maxSelections: 0,
            isRequired: true,
            sortOrder: 30,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "healthcare",
            labelEn: "What matters most right now?",
            labelAr: "ما الأهم بالنسبة لك الآن؟",
            hintEn: prioritiesHintEn,
            hintAr: prioritiesHintAr,
            iconKey: "target",
            options: new[]
            {
                new OptionDef(
                    "ehr",
                    "Patient records / EHR",
                    "السجلات الطبية للمرضى / EHR",
                    null,
                    null,
                    "file-text",
                    10,
                    15
                ),
                new OptionDef(
                    "scheduling",
                    "Appointments & scheduling",
                    "المواعيد والجدولة",
                    null,
                    null,
                    "calendar",
                    20,
                    10
                ),
                new OptionDef(
                    "billing",
                    "Billing & claims",
                    "الفوترة والمطالبات",
                    null,
                    null,
                    "receipt",
                    30,
                    10
                ),
                new OptionDef(
                    "compliance_hipaa",
                    "Compliance (HIPAA)",
                    "الامتثال (HIPAA)",
                    null,
                    null,
                    "shield",
                    40,
                    25
                ),
                new OptionDef(
                    "telehealth",
                    "Telehealth",
                    "الرعاية الصحية عن بُعد",
                    null,
                    null,
                    "video",
                    50,
                    10
                ),
                new OptionDef(
                    "interoperability",
                    "Interoperability (HL7/FHIR)",
                    "قابلية التشغيل البيني (HL7/FHIR)",
                    null,
                    null,
                    "activity",
                    60,
                    20
                ),
                new OptionDef(
                    "audit_logs",
                    "Audit logs & access control",
                    "سجلات التدقيق والتحكم بالوصول",
                    null,
                    null,
                    "lock",
                    70,
                    20
                ),
                new OptionDef(
                    "multi_site",
                    "Multi-site management",
                    "إدارة المواقع المتعددة",
                    null,
                    null,
                    "network",
                    80,
                    35,
                    relevanceBoost: 15,
                    conditions: new[]
                    {
                        new ConditionDef("scale_healthcare", new[] { "beds_200_plus", "network" }),
                    }
                ),
                new OptionDef(
                    "dedicated_sla",
                    "Dedicated SLA & support",
                    "اتفاقية مستوى خدمة ودعم مخصّص",
                    null,
                    null,
                    "headphones",
                    90,
                    25,
                    relevanceBoost: 10,
                    conditions: new[]
                    {
                        new ConditionDef(
                            "scale_healthcare",
                            new[] { "beds_50_200", "beds_200_plus", "network" }
                        ),
                    }
                ),
            },
            isActive: false,
            created,
            updated
        );

        // Q3 sports — spans Venue (facility booking), Academy (multi-sport athlete
        // development), and Football Intelligence (match/position evaluation).
        (created, updated) = await UpsertQuestionAsync(
            questionRepo,
            unitOfWork,
            key: "priorities_sports",
            editionCategoryId: sportsCat?.Id,
            questionType: QuestionType.MultiSelect,
            minSelections: 3,
            maxSelections: 0,
            isRequired: true,
            sortOrder: 30,
            dependsOnQuestionKey: "business_type",
            dependsOnAnswerValue: "sports",
            labelEn: "What matters most right now?",
            labelAr: "ما الأهم بالنسبة لك الآن؟",
            hintEn: prioritiesHintEn,
            hintAr: prioritiesHintAr,
            iconKey: "target",
            options: new[]
            {
                new OptionDef(
                    "booking",
                    "Facility booking & scheduling",
                    "حجز المنشآت والجدولة",
                    null,
                    null,
                    "calendar",
                    10,
                    15
                ),
                new OptionDef(
                    "utilization",
                    "Reduce no-shows, boost utilization",
                    "تقليل التغيّب وزيادة الاستغلال",
                    null,
                    null,
                    "trending-up",
                    20,
                    15
                ),
                new OptionDef(
                    "athlete_dev",
                    "Athlete & player development tracking",
                    "تتبّع تطوّر اللاعبين",
                    null,
                    null,
                    "trophy",
                    30,
                    20
                ),
                new OptionDef(
                    "programs",
                    "Multi-sport program management",
                    "إدارة برامج متعددة الرياضات",
                    null,
                    null,
                    "layers",
                    40,
                    15
                ),
                new OptionDef(
                    "match_intelligence",
                    "Match & performance intelligence",
                    "ذكاء المباريات والأداء",
                    null,
                    null,
                    "bar-chart-2",
                    50,
                    20
                ),
                new OptionDef(
                    "position_trials",
                    "Position trials & scouting",
                    "تجارب المراكز والاستكشاف",
                    null,
                    null,
                    "target",
                    60,
                    15
                ),
                new OptionDef(
                    "communication",
                    "Parent & member communication",
                    "التواصل مع أولياء الأمور والأعضاء",
                    null,
                    null,
                    "message-circle",
                    70,
                    10
                ),
                new OptionDef(
                    "multi_venue_ops",
                    "Multi-venue operations",
                    "إدارة منشآت متعددة",
                    null,
                    null,
                    "network",
                    80,
                    30,
                    relevanceBoost: 15,
                    conditions: new[]
                    {
                        new ConditionDef(
                            "scale_sports",
                            new[] { "multi_venue", "league_federation" }
                        ),
                    }
                ),
                new OptionDef(
                    "dedicated_support",
                    "Dedicated support & SLA",
                    "دعم مخصّص واتفاقية مستوى الخدمة",
                    null,
                    null,
                    "headphones",
                    90,
                    25,
                    relevanceBoost: 10,
                    conditions: new[]
                    {
                        new ConditionDef(
                            "scale_sports",
                            new[] { "multi_venue", "multi_academy", "league_federation" }
                        ),
                    }
                ),
            },
            isActive: true,
            created,
            updated
        );

        // ═══════════════════════════════════════════════════════════════════════
        //  Deactivate obsolete pre-redesign system questions
        // ═══════════════════════════════════════════════════════════════════════
        var deactivated = await DeactivateObsoleteQuestionsAsync(
            questionRepo,
            unitOfWork,
            logger,
            "team_size",
            "priorities"
        );

        logger.LogInformation(
            "OnboardingQuestionSeeder: complete — {Created} created, {Updated} updated, {Deactivated} obsolete questions deactivated.",
            created,
            updated,
            deactivated
        );
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private static async Task<(int Created, int Updated)> UpsertQuestionAsync(
        IOnboardingQuestionRepository questionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        string key,
        Guid? editionCategoryId,
        QuestionType questionType,
        int minSelections,
        int maxSelections,
        bool isRequired,
        int sortOrder,
        string? dependsOnQuestionKey,
        string? dependsOnAnswerValue,
        string labelEn,
        string labelAr,
        string? hintEn,
        string? hintAr,
        string? iconKey,
        IEnumerable<OptionDef> options,
        bool isActive,
        int created,
        int updated
    )
    {
        // Load the full tracked graph (Options + their Conditions) so upserts are idempotent.
        // FindAsync does NOT eager-load navigations and lazy-loading proxies are disabled,
        // so we must Include explicitly here or re-runs would treat every child as new.
        var existing = await questionRepo
            .AsQueryable()
            .Where(q => q.Key == key && q.IsSystem && !q.IsDeleted)
            .Include(q => q.Options)
                .ThenInclude(o => o.Conditions)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            // Update mutable scalar fields (never change Key or Id)
            existing.EditionCategoryId = editionCategoryId;
            existing.QuestionType = questionType;
            existing.MinSelections = minSelections;
            existing.MaxSelections = maxSelections;
            existing.IsRequired = isRequired;
            existing.SortOrder = sortOrder;
            existing.DependsOnQuestionKey = dependsOnQuestionKey;
            existing.DependsOnAnswerValue = dependsOnAnswerValue;
            existing.LabelEn = labelEn;
            existing.LabelAr = labelAr;
            existing.HintEn = hintEn;
            existing.HintAr = hintAr;
            existing.IconKey = iconKey;
            existing.IsSystem = true;
            existing.IsActive = isActive;
            questionRepo.Update(existing);

            // Deactivate any existing options that are no longer passed in seed definitions
            var passedValues = options.Select(o => o.Value).ToHashSet();
            foreach (var opt in existing.Options)
            {
                if (!passedValues.Contains(opt.Value))
                {
                    opt.IsActive = false;
                }
            }

            foreach (var optDef in options)
            {
                var existingOpt = existing.Options.FirstOrDefault(o => o.Value == optDef.Value);
                if (existingOpt is not null)
                {
                    existingOpt.LabelEn = optDef.LabelEn;
                    existingOpt.LabelAr = optDef.LabelAr;
                    existingOpt.SublabelEn = optDef.SublabelEn;
                    existingOpt.SublabelAr = optDef.SublabelAr;
                    existingOpt.IconKey = optDef.IconKey;
                    existingOpt.SortOrder = optDef.SortOrder;
                    existingOpt.SignalWeight = optDef.SignalWeight;
                    existingOpt.RelevanceBoost = optDef.RelevanceBoost;
                    existingOpt.IsActive = true;
                    UpsertConditions(existingOpt, optDef.Conditions);
                }
                else
                {
                    var newOpt = new OnboardingAnswerOption
                    {
                        Id = Guid.NewGuid(),
                        OnboardingQuestionId = existing.Id,
                        Value = optDef.Value,
                        LabelEn = optDef.LabelEn,
                        LabelAr = optDef.LabelAr,
                        SublabelEn = optDef.SublabelEn,
                        SublabelAr = optDef.SublabelAr,
                        IconKey = optDef.IconKey,
                        SortOrder = optDef.SortOrder,
                        SignalWeight = optDef.SignalWeight,
                        RelevanceBoost = optDef.RelevanceBoost,
                        IsActive = true,
                    };
                    UpsertConditions(newOpt, optDef.Conditions);
                    existing.Options.Add(newOpt);
                }
            }

            await unitOfWork.SaveChangesAsync();
            return (created, updated + 1);
        }

        // New question — create with all options + conditions
        var questionId = Guid.NewGuid();
        var optionEntities = options
            .Select(o =>
            {
                var opt = new OnboardingAnswerOption
                {
                    Id = Guid.NewGuid(),
                    OnboardingQuestionId = questionId,
                    Value = o.Value,
                    LabelEn = o.LabelEn,
                    LabelAr = o.LabelAr,
                    SublabelEn = o.SublabelEn,
                    SublabelAr = o.SublabelAr,
                    IconKey = o.IconKey,
                    SortOrder = o.SortOrder,
                    SignalWeight = o.SignalWeight,
                    RelevanceBoost = o.RelevanceBoost,
                    IsActive = true,
                };
                UpsertConditions(opt, o.Conditions);
                return opt;
            })
            .ToList();

        var question = new OnboardingQuestion
        {
            Id = questionId,
            Key = key,
            EditionCategoryId = editionCategoryId,
            QuestionType = questionType,
            MinSelections = minSelections,
            MaxSelections = maxSelections,
            IsRequired = isRequired,
            SortOrder = sortOrder,
            DependsOnQuestionKey = dependsOnQuestionKey,
            DependsOnAnswerValue = dependsOnAnswerValue,
            LabelEn = labelEn,
            LabelAr = labelAr,
            HintEn = hintEn,
            HintAr = hintAr,
            IconKey = iconKey,
            IsSystem = true,
            IsActive = isActive,
            Options = optionEntities,
        };

        await questionRepo.AddAsync(question);
        await unitOfWork.SaveChangesAsync();
        return (created + 1, updated);
    }

    /// <summary>
    /// Upserts an option's visibility conditions, keyed by DependsOnQuestionKey:
    ///   - existing matching condition updated in place + reactivated;
    ///   - new conditions inserted;
    ///   - conditions present on the option but not in the seed spec are deactivated.
    /// </summary>
    private static void UpsertConditions(
        OnboardingAnswerOption option,
        IReadOnlyList<ConditionDef> conditionDefs
    )
    {
        // Deactivate any existing condition no longer in the spec (idempotent removal).
        foreach (var existingCond in option.Conditions)
        {
            var stillWanted = conditionDefs.Any(d =>
                d.DependsOnQuestionKey == existingCond.DependsOnQuestionKey
            );
            if (!stillWanted)
                existingCond.IsActive = false;
        }

        foreach (var def in conditionDefs)
        {
            var existingCond = option.Conditions.FirstOrDefault(c =>
                c.DependsOnQuestionKey == def.DependsOnQuestionKey
            );

            if (existingCond is not null)
            {
                existingCond.MatchValues = def.MatchValues;
                existingCond.MatchMode = def.MatchMode;
                existingCond.IsActive = true;
            }
            else
            {
                option.Conditions.Add(
                    new OnboardingAnswerOptionCondition
                    {
                        Id = Guid.NewGuid(),
                        AnswerOptionId = option.Id,
                        DependsOnQuestionKey = def.DependsOnQuestionKey,
                        MatchValues = def.MatchValues,
                        MatchMode = def.MatchMode,
                        IsActive = true,
                    }
                );
            }
        }
    }

    /// <summary>
    /// Deactivates the given obsolete system questions (and all their options) by Key
    /// so they are excluded from the active onboarding flow. Soft action — no hard delete.
    /// </summary>
    private static async Task<int> DeactivateObsoleteQuestionsAsync(
        IOnboardingQuestionRepository questionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger logger,
        params string[] obsoleteKeys
    )
    {
        int deactivated = 0;

        foreach (var key in obsoleteKeys)
        {
            var question = await questionRepo
                .AsQueryable()
                .Where(q => q.Key == key && q.IsSystem && !q.IsDeleted)
                .Include(q => q.Options)
                .FirstOrDefaultAsync();

            if (question is null || !question.IsActive)
                continue;

            question.IsActive = false;
            foreach (var opt in question.Options)
                opt.IsActive = false;

            questionRepo.Update(question);
            await unitOfWork.SaveChangesAsync();
            deactivated++;
            logger.LogInformation(
                "OnboardingQuestionSeeder: deactivated obsolete system question '{Key}' (Id={Id}).",
                key,
                question.Id
            );
        }

        return deactivated;
    }

    // ── Internal records for seed definitions ───────────────────────────────────

    private sealed record OptionDef
    {
        public string Value { get; }
        public string LabelEn { get; }
        public string LabelAr { get; }
        public string? SublabelEn { get; }
        public string? SublabelAr { get; }
        public string? IconKey { get; }
        public int SortOrder { get; }
        public int SignalWeight { get; }
        public int RelevanceBoost { get; }
        public IReadOnlyList<ConditionDef> Conditions { get; }

        public OptionDef(
            string value,
            string labelEn,
            string labelAr,
            string? sublabelEn,
            string? sublabelAr,
            string? iconKey,
            int sortOrder,
            int signalWeight,
            int relevanceBoost = 0,
            IReadOnlyList<ConditionDef>? conditions = null
        )
        {
            Value = value;
            LabelEn = labelEn;
            LabelAr = labelAr;
            SublabelEn = sublabelEn;
            SublabelAr = sublabelAr;
            IconKey = iconKey;
            SortOrder = sortOrder;
            SignalWeight = signalWeight;
            RelevanceBoost = relevanceBoost;
            Conditions = conditions ?? Array.Empty<ConditionDef>();
        }
    }

    private sealed record ConditionDef
    {
        public string DependsOnQuestionKey { get; }
        public IReadOnlyList<string> MatchValues { get; }
        public ConditionMatchMode MatchMode { get; }

        public ConditionDef(
            string dependsOnQuestionKey,
            IReadOnlyList<string> matchValues,
            ConditionMatchMode matchMode = ConditionMatchMode.AnyOf
        )
        {
            DependsOnQuestionKey = dependsOnQuestionKey;
            MatchValues = matchValues;
            MatchMode = matchMode;
        }
    }
}
