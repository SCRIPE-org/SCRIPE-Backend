
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial onboarding questions (with answer options) used by the
/// Intelligence Engine signup flow. Safe to run multiple times (idempotent).
///
/// Upsert strategy:
///   - Questions identified by stable Key + IsSystem.
///   - On update: scalar fields overwritten; new options inserted by Value slug;
///     existing option records are updated in-place. Options are never deleted
///     automatically — remove them via admin UI if needed.
///   - On first insert: question + all options created together.
/// </summary>
public static class OnboardingQuestionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var questionRepo = scope.ServiceProvider.GetRequiredService<IOnboardingQuestionRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("OnboardingQuestionSeeder");

        int created = 0, updated = 0;

        // ── Q1: team_size ─────────────────────────────────────────────────────
        (created, updated) = await UpsertQuestionAsync(
            questionRepo, unitOfWork,
            key: "team_size",
            questionType: QuestionType.SingleSelect,
            minSelections: 1,
            maxSelections: 1,
            isRequired: true,
            sortOrder: 10,
            labelEn: "How large is your team?",
            labelAr: "ما حجم فريقك؟",
            hintEn: "This helps us recommend the right tier for your needs.",
            hintAr: "يساعدنا هذا في اقتراح الخطة المناسبة لاحتياجاتك.",
            iconKey: "users",
            options: new[]
            {
                new OptionDef("solo",       "Just me",        "أنا فقط",         null, null, "user",        10,  0),
                new OptionDef("small",      "2–10 people",    "٢–١٠ أشخاص",     null, null, "users",       20, 10),
                new OptionDef("medium",     "11–50 people",   "١١–٥٠ شخصاً",   null, null, "users-round", 30, 20),
                new OptionDef("large",      "51–200 people",  "٥١–٢٠٠ شخص",    null, null, "building-2",  40, 30),
                new OptionDef("enterprise", "200+ people",    "٢٠٠+ شخص",       null, null, "landmark",    50, 50),
            },
            created, updated);

        // ── Q2: priorities ────────────────────────────────────────────────────
        (created, updated) = await UpsertQuestionAsync(
            questionRepo, unitOfWork,
            key: "priorities",
            questionType: QuestionType.MultiSelect,
            minSelections: 1,
            maxSelections: 3,
            isRequired: true,
            sortOrder: 20,
            labelEn: "What matters most to your business?",
            labelAr: "ما الذي يهم عملك أكثر؟",
            hintEn: "Pick up to 3. We'll tailor a plan around your core needs.",
            hintAr: "اختر حتى ٣ أولويات. سنصمم خطة حول احتياجاتك الأساسية.",
            iconKey: "target",
            options: new[]
            {
                new OptionDef("growth",       "Growing fast",            "النمو السريع",
                    "Scale users, storage, and integrations",
                    "توسيع المستخدمين والتخزين والتكاملات",
                    "trending-up",  10, 10),
                new OptionDef("compliance",   "Compliance & Security",   "الامتثال والأمان",
                    "Audit logs, RBAC, and data residency",
                    "سجلات التدقيق والصلاحيات وإقامة البيانات",
                    "shield",       20, 20),
                new OptionDef("automation",   "Workflow Automation",     "أتمتة سير العمل",
                    "Save time with rules, triggers, and approvals",
                    "وفر الوقت بالقواعد والمشغلات والموافقات",
                    "zap",          30, 10),
                new OptionDef("analytics",    "Advanced Analytics",      "التحليلات المتقدمة",
                    "Custom reports and real-time dashboards",
                    "تقارير مخصصة ولوحات بيانات فورية",
                    "bar-chart-2",  40, 15),
                new OptionDef("integrations", "Integrations & API",      "التكاملات وواجهة API",
                    "Connect your existing tools and workflows",
                    "اربط أدواتك وسير عملك الحالية",
                    "plug",         50, 10),
            },
            created, updated);

        logger.LogInformation(
            "OnboardingQuestionSeeder: complete — {Created} created, {Updated} updated.",
            created, updated);
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private static async Task<(int Created, int Updated)> UpsertQuestionAsync(
        IOnboardingQuestionRepository questionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        string key,
        QuestionType questionType,
        int minSelections,
        int maxSelections,
        bool isRequired,
        int sortOrder,
        string labelEn,
        string labelAr,
        string? hintEn,
        string? hintAr,
        string? iconKey,
        IEnumerable<OptionDef> options,
        int created,
        int updated)
    {
        var items = await questionRepo.FindAsync(q => q.Key == key && q.IsSystem);
        var existing = items.FirstOrDefault();

        if (existing is not null)
        {
            // Update mutable scalar fields (never change Key or Id)
            existing.QuestionType = questionType;
            existing.MinSelections = minSelections;
            existing.MaxSelections = maxSelections;
            existing.IsRequired = isRequired;
            existing.SortOrder = sortOrder;
            existing.LabelEn = labelEn;
            existing.LabelAr = labelAr;
            existing.HintEn = hintEn;
            existing.HintAr = hintAr;
            existing.IconKey = iconKey;
            existing.IsSystem = true;
            questionRepo.Update(existing);

            // Upsert options: add new ones by Value slug, update existing ones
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
                    existingOpt.IsActive = true;
                }
                else
                {
                    existing.Options.Add(new OnboardingAnswerOption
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
                        IsActive = true,
                    });
                }
            }

            await unitOfWork.SaveChangesAsync();
            return (created, updated + 1);
        }

        // New question — create with all options
        var questionId = Guid.NewGuid();
        var optionEntities = options.Select(o => new OnboardingAnswerOption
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
            IsActive = true,
        }).ToList();

        var question = new OnboardingQuestion
        {
            Id = questionId,
            Key = key,
            EditionCategoryId = null,   // global
            QuestionType = questionType,
            MinSelections = minSelections,
            MaxSelections = maxSelections,
            IsRequired = isRequired,
            SortOrder = sortOrder,
            LabelEn = labelEn,
            LabelAr = labelAr,
            HintEn = hintEn,
            HintAr = hintAr,
            IconKey = iconKey,
            IsSystem = true,
            IsActive = true,
            Options = optionEntities,
        };

        await questionRepo.AddAsync(question);
        await unitOfWork.SaveChangesAsync();
        return (created + 1, updated);
    }

    // ── Internal record for option seed definitions ────────────────────────────

    private sealed record OptionDef(
        string Value,
        string LabelEn,
        string LabelAr,
        string? SublabelEn,
        string? SublabelAr,
        string? IconKey,
        int SortOrder,
        int SignalWeight);
}
