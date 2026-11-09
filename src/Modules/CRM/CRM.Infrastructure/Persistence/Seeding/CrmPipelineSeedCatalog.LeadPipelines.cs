using System.Text.Json;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Lead workflow pipeline seed catalog for <see cref="CrmPipelineSeedCatalog"/>.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    private static CrmPipeline CreateSeed(
        Guid? tenantId,
        string key,
        string entityType,
        bool isDefault,
        string nameEn,
        string nameAr,
        (
            string stageKey,
            int order,
            string labelEn,
            string labelAr,
            int prob,
            string cat,
            bool triggerConv,
            string? reqJson
        )[] stages,
        (string fromKey, string toKey, string dir, string nameEn, string nameAr)[] transitions
    )
    {
        var pId = Guid.NewGuid();
        var p = new CrmPipeline
        {
            Id = pId,
            Key = key,
            EntityType = entityType,
            IsDefault = isDefault,
            NameEn = nameEn,
            NameAr = nameAr,
            Version = 1,
        };
        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            p.TenantId = tenantId.Value;
        }
        foreach (var s in stages)
        {
            var stg = new CrmPipelineStage
            {
                Id = Guid.NewGuid(),
                PipelineId = pId,
                StageKey = s.stageKey,
                SortOrder = s.order,
                LabelEn = s.labelEn,
                LabelAr = s.labelAr,
                ProbabilityPercent = s.prob,
                StatusCategory = s.cat,
                TriggerDealConversion = s.triggerConv,
                RequiredExitFieldsJson = s.reqJson,
            };
            if (tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                stg.TenantId = tenantId.Value;
            }
            p.Stages.Add(stg);
        }
        var trJsonItems = new List<object>();
        foreach (var tr in transitions)
        {
            var trId = Guid.NewGuid();
            var relTr = new CrmPipelineTransition
            {
                Id = trId,
                PipelineId = pId,
                NameEn = tr.nameEn,
                NameAr = tr.nameAr,
                FromStageKeysJson = JsonSerializer.Serialize(new[] { tr.fromKey }),
                ToStageKey = tr.toKey,
                Direction = tr.dir,
                DomainEventKey = "GenericEvent",
            };
            if (tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                relTr.TenantId = tenantId.Value;
            }
            p.Transitions.Add(relTr);
            trJsonItems.Add(
                new
                {
                    id = $"tr-{key}-{tr.fromKey}-{tr.toKey}",
                    nameEn = tr.nameEn,
                    nameAr = tr.nameAr,
                    fromStageKey = tr.fromKey,
                    fromStageKeys = new[] { tr.fromKey },
                    toStageKey = tr.toKey,
                    direction = tr.dir,
                    rules = new
                    {
                        allowRollback = true,
                        requiredPermission = (string?)null,
                        blockIfLinkedDealProgressed = tr.fromKey == "lead.converted",
                        promptForComment = false,
                        promptFields = Array.Empty<string>(),
                        requireVerifiedParty = false,
                        requireEstimatedAmountPositive = false,
                        requireTargetCloseDate = false,
                        requiredFieldKeys = Array.Empty<string>(),
                        triggerDealConversion = false,
                        autoCreateWorkTask = false,
                    },
                }
            );
        }
        p.TransitionsJson = JsonSerializer.Serialize(trJsonItems);
        return p;
    }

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
                        "done",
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
