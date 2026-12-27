using System.Text.Json;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seed builder helper methods for constructing <see cref="CrmPipeline"/> catalog definitions.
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
            var isLost = string.Equals(s.cat, "lost", StringComparison.OrdinalIgnoreCase);
            var isDone = string.Equals(s.cat, "done", StringComparison.OrdinalIgnoreCase);
            int canvasX;
            int canvasY;
            if (isLost)
            {
                var nonLostCount = stages.Count(st =>
                    !string.Equals(st.cat, "lost", StringComparison.OrdinalIgnoreCase)
                );
                canvasX = 80 + ((nonLostCount - 1) * 460);
                canvasY = 360;
            }
            else if (
                isDone
                && stages.Any(st =>
                    string.Equals(st.cat, "lost", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                canvasX = 80 + ((s.order - 1) * 460);
                canvasY = 60;
            }
            else
            {
                canvasX = 80 + ((s.order - 1) * 460);
                canvasY = 120;
            }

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
                CanvasX = canvasX,
                CanvasY = canvasY,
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
            var sourcePort =
                tr.dir == "backward" ? "bottom-2" : (tr.fromKey == "*" ? "right-3" : "right-2");
            var targetPort =
                tr.dir == "backward"
                    ? (tr.fromKey == "lead.disqualified" ? "bottom-1" : "bottom-2")
                    : "left-2";

            var relTr = new CrmPipelineTransition
            {
                Id = trId,
                PipelineId = pId,
                NameEn = tr.nameEn,
                NameAr = tr.nameAr,
                FromStageKeysJson = JsonSerializer.Serialize(new[] { tr.fromKey }),
                ToStageKey = tr.toKey,
                Direction = tr.dir,
                SourcePort = sourcePort,
                TargetPort = targetPort,
                DomainEventKey = "GenericEvent",
            };
            if (tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                relTr.TenantId = tenantId.Value;
            }
            var isDisqualify = tr.toKey == "lead.disqualified";
            var isReopen = tr.fromKey == "lead.disqualified" && tr.toKey == "lead.working";
            var isConvert = stages.Any(s =>
                string.Equals(s.stageKey, tr.toKey, StringComparison.OrdinalIgnoreCase)
                && s.triggerConv
            );

            var promptFields =
                isDisqualify ? new[] { "disqualificationReasonCode", "reason" }
                : isReopen ? new[] { "reason", "stageTransitionNote" }
                : isConvert ? new[] { "qualificationNotes" }
                : Array.Empty<string>();

            var reqFieldKeys = isDisqualify
                ? new[] { "disqualificationReasonCode" }
                : Array.Empty<string>();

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
                    sourcePort = sourcePort,
                    targetPort = targetPort,
                    rules = new
                    {
                        allowRollback = !isDisqualify,
                        requiredPermission = (string?)null,
                        blockIfLinkedDealProgressed = tr.fromKey == "lead.converted"
                            || tr.fromKey == "lead.deal",
                        promptForComment = isDisqualify || isReopen,
                        promptFields = promptFields,
                        requireVerifiedContact = false,
                        requireEstimatedAmountPositive = false,
                        requireTargetCloseDate = false,
                        requiredFieldKeys = reqFieldKeys,
                        triggerDealConversion = isConvert,
                        autoCreateWorkTask = false,
                    },
                }
            );
        }
        p.TransitionsJson = JsonSerializer.Serialize(trJsonItems);
        return p;
    }
}
