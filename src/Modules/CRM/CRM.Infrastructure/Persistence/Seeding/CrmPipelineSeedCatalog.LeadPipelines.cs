using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Lead workflow pipeline seed catalog for <see cref="CrmPipelineSeedCatalog"/>.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    public static IReadOnlyList<CrmPipeline> BuildLeadWorkflowCatalog(Guid? tenantId) =>
        new List<CrmPipeline>
        {
            CreateSeed(
                tenantId,
                "lead.default",
                "lead",
                true,
                "Standard Leads Qualification Workflow",
                "مسار تأهيل العملاء المحتملين القياسي",
                new[]
                {
                    ("lead.new", 1, "New Intake", "جديد", 10, "todo", false, (string?)null),
                    (
                        "lead.working",
                        2,
                        "Working (In Progress)",
                        "قيد المتابعة",
                        30,
                        "in_progress",
                        false,
                        (string?)null
                    ),
                    (
                        "lead.qualified",
                        3,
                        "Qualified",
                        "مؤهل",
                        60,
                        "in_progress",
                        false,
                        "[\"qualificationNotes\"]"
                    ),
                    (
                        "lead.converted",
                        4,
                        "Converted to Deal",
                        "تم التحويل",
                        100,
                        "done",
                        true,
                        (string?)null
                    ),
                    (
                        "lead.disqualified",
                        5,
                        "Disqualified",
                        "مستبعد",
                        0,
                        "lost",
                        false,
                        "[\"disqualificationReasonCode\"]"
                    ),
                },
                new[]
                {
                    ("lead.new", "lead.working", "forward", "Start Working", "بدء المتابعة"),
                    ("lead.working", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    ("lead.working", "lead.qualified", "forward", "Qualify Lead", "تأهيل العميل"),
                    (
                        "lead.qualified",
                        "lead.working",
                        "backward",
                        "Return to Working",
                        "إرجاع للمتابعة"
                    ),
                    (
                        "lead.qualified",
                        "lead.converted",
                        "forward",
                        "Convert to Deal",
                        "تحويل لصفقة"
                    ),
                    (
                        "lead.converted",
                        "lead.qualified",
                        "backward",
                        "Revert to Qualified",
                        "إرجاع إلى مؤهل"
                    ),
                    ("*", "lead.disqualified", "global", "Disqualify Lead", "استبعاد العميل"),
                    (
                        "lead.disqualified",
                        "lead.working",
                        "backward",
                        "Reopen to Working",
                        "إعادة فتح للمتابعة"
                    ),
                }
            ),
            CreateSeed(
                tenantId,
                "lead.two_stage",
                "lead",
                false,
                "2-Stage Express Leads (New → Converted)",
                "مسار العملاء السريع (جديد ← تم التحويل)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 25, "todo", false, (string?)null),
                    (
                        "lead.converted",
                        2,
                        "Converted",
                        "تم التحويل",
                        100,
                        "done",
                        true,
                        (string?)null
                    ),
                },
                new[]
                {
                    ("lead.new", "lead.converted", "forward", "Convert to Deal", "تحويل لصفقة"),
                    ("lead.converted", "lead.new", "backward", "Revert to New", "إرجاع لجديد"),
                }
            ),
            CreateSeed(
                tenantId,
                "lead.three_stage_deal",
                "lead",
                false,
                "3-Stage Custom Lead Pipeline (New → Converted → Deal)",
                "مسار 3 مراحل (جديد ← محول مبدئياً ← صفقة)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 20, "todo", false, (string?)null),
                    (
                        "lead.converted",
                        2,
                        "Converted",
                        "محول مبدئياً",
                        65,
                        "in_progress",
                        false,
                        (string?)null
                    ),
                    ("lead.deal", 3, "Deal", "صفقة", 100, "done", true, (string?)null),
                },
                new[]
                {
                    (
                        "lead.new",
                        "lead.converted",
                        "forward",
                        "Mark Converted (Pre-Deal)",
                        "تحويل مبدئي"
                    ),
                    ("lead.converted", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    ("lead.converted", "lead.deal", "forward", "Convert to Deal", "ترقية لصفقة"),
                }
            ),
            CreateSeed(
                tenantId,
                "lead.standalone_manual",
                "lead",
                false,
                "Standalone Manual Leads (Decoupled from Deals)",
                "مسار العملاء المستقل (بدون ربط تلقائي بالصفقات)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 20, "todo", false, (string?)null),
                    (
                        "lead.working",
                        2,
                        "Working",
                        "قيد المتابعة",
                        50,
                        "in_progress",
                        false,
                        (string?)null
                    ),
                    (
                        "lead.converted",
                        3,
                        "Converted (Standalone)",
                        "مكتمل (مستقل)",
                        100,
                        "done",
                        false,
                        (string?)null
                    ),
                },
                new[]
                {
                    ("lead.new", "lead.working", "forward", "Start Working", "بدء المتابعة"),
                    ("lead.working", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    (
                        "lead.working",
                        "lead.converted",
                        "forward",
                        "Complete Lead Manually",
                        "إكمال العميل يدوياً"
                    ),
                }
            ),
        };
}
