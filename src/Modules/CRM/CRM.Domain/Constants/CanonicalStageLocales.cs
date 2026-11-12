using System.Diagnostics.CodeAnalysis;

namespace CRM.Domain.Constants;

/// <summary>
/// Canonical localized display names and stage labels for CRM pipelines and stages.
/// Centralized in Domain so Application and Infrastructure share identical fallback definitions.
/// </summary>
public static class CanonicalStageLocales
{
    private static readonly Dictionary<string, string> StageLabelsAr =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["default.discovery"] = "الاستكشاف",
            ["default.qualification"] = "التأهيل",
            ["default.solution_fit"] = "ملاءمة الحل",
            ["default.proposal"] = "تقديم العرض",
            ["default.negotiation"] = "التفاوض",
            ["default.closed_won"] = "إغلاق ناجح",
            ["terminal-won"] = "إغلاق ناجح",
            ["default.closed_lost"] = "إغلاق خاسر",
            ["terminal-lost"] = "إغلاق خاسر",
            ["lead.new"] = "جديد",
            ["lead.working"] = "قيد المتابعة",
            ["lead.qualified"] = "مؤهل",
            ["lead.converted"] = "تم التحويل",
            ["lead.disqualified"] = "مستبعد",
            ["lead.deal"] = "صفقة",
        };

    private static readonly Dictionary<string, string> PipelineNamesAr =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["default"] = "مسار الصفقات القياسي",
            ["lead.default"] = "مسار تأهيل العملاء المحتملين القياسي",
            ["lead.two_stage"] = "مسار العملاء السريع (جديد ← تم التحويل)",
            ["lead.three_stage_deal"] = "مسار 3 مراحل (جديد ← محول مبدئياً ← صفقة)",
            ["lead.standalone_manual"] = "مسار العملاء المستقل (بدون ربط تلقائي بالصفقات)",
            ["deal.fast_track"] = "مسار الصفقات السريع (مرحلتان)",
            ["deal.sports_sponsorship"] = "مسار الرعايات الرياضية وحقوق التسمية",
            ["deal.academy_enrollment"] = "مسار تسجيل الأكاديمية وتجارب الأداء",
            ["deal.venue_block_booking"] = "مسار حجوزات الملاعب والفعاليات الكبرى",
        };

    /// <summary>
    /// Attempts to resolve canonical Arabic label for known stage keys.
    /// </summary>
    public static bool TryGetStageLabelAr(
        string stageKey,
        [NotNullWhen(true)] out string? labelAr
    ) => StageLabelsAr.TryGetValue(stageKey, out labelAr);

    /// <summary>
    /// Attempts to resolve canonical Arabic name for known pipeline keys.
    /// </summary>
    public static bool TryGetPipelineNameAr(
        string key,
        [NotNullWhen(true)] out string? nameAr
    ) => PipelineNamesAr.TryGetValue(key, out nameAr);
}
