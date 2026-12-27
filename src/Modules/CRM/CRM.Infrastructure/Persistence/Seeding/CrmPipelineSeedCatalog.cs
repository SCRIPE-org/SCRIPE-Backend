using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Canonical Deal and Lead workflow pipeline catalog and governance configuration builders for CRM seeding.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    /// <summary>
    /// Builds the default commercial deal pipeline with its 5 canonical stages for a tenant.
    /// </summary>
    public static CrmPipeline CreateDefaultDealPipeline(Guid tenantId)
    {
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            TransitionsJson = BuildDefaultDealPipelineTransitionsJson(),
        };

        pipeline.Stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.discovery",
                SortOrder = 1,
                LabelEn = "Discovery",
                LabelAr = "الاستكشاف",
                ProbabilityPercent = 10,
                StatusCategory = "todo",
                SlaTargetDays = 7,
                CanvasX = 80,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.qualification",
                SortOrder = 2,
                LabelEn = "Qualification",
                LabelAr = "التأهيل",
                ProbabilityPercent = 25,
                StatusCategory = "in_progress",
                SlaTargetDays = 10,
                CanvasX = 540,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.solution_fit",
                SortOrder = 3,
                LabelEn = "Solution Fit",
                LabelAr = "ملاءمة الحل",
                ProbabilityPercent = 50,
                StatusCategory = "in_progress",
                SlaTargetDays = 14,
                RequiredExitFieldsJson = "[\"solutionFitConfirmed\"]",
                CanvasX = 1000,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.proposal",
                SortOrder = 4,
                LabelEn = "Proposal",
                LabelAr = "تقديم العرض",
                ProbabilityPercent = 75,
                StatusCategory = "in_progress",
                SlaTargetDays = 14,
                RequiredExitFieldsJson = "[\"canonicalContactId\",\"estimatedAmount\"]",
                CanvasX = 1460,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.negotiation",
                SortOrder = 5,
                LabelEn = "Negotiation",
                LabelAr = "التفاوض",
                ProbabilityPercent = 90,
                StatusCategory = "in_progress",
                SlaTargetDays = 21,
                RequiredExitFieldsJson = "[\"canonicalContactId\",\"targetCloseDate\"]",
                CanvasX = 1920,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.closed_won",
                SortOrder = 6,
                LabelEn = "Closed Won",
                LabelAr = "إغلاق ناجح",
                ProbabilityPercent = 100,
                StatusCategory = "done",
                SlaTargetDays = 0,
                CanvasX = 2380,
                CanvasY = 60,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                StageKey = "default.closed_lost",
                SortOrder = 7,
                LabelEn = "Closed Lost",
                LabelAr = "إغلاق خاسر",
                ProbabilityPercent = 0,
                StatusCategory = "lost",
                SlaTargetDays = 0,
                CanvasX = 2380,
                CanvasY = 360,
                PropertiesJson = "{\"allowInboundFromAny\":true}",
            },
        };

        return pipeline;
    }

    /// <summary>
    /// Ensures that the default commercial pipeline stages have canonical win probabilities and SLA target days.
    /// </summary>
    public static bool EnsureCanonicalDefaultStageMetadata(CrmPipeline pipeline)
    {
        if (
            !string.Equals(pipeline.Key, "default", StringComparison.OrdinalIgnoreCase)
            || pipeline.Stages.Count == 0
        )
        {
            return false;
        }

        var modified = false;

        // Ensure 7 canonical stages exist (add closed_won and closed_lost if missing)
        if (
            !pipeline.Stages.Any(s =>
                string.Equals(s.StageKey, "default.closed_won", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            pipeline.Stages.Add(
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = pipeline.TenantId,
                    PipelineId = pipeline.Id,
                    StageKey = "default.closed_won",
                    SortOrder = 6,
                    LabelEn = "Closed Won",
                    LabelAr = "إغلاق ناجح",
                    ProbabilityPercent = 100,
                    StatusCategory = "done",
                    SlaTargetDays = 0,
                    CanvasX = 2380,
                    CanvasY = 60,
                }
            );
            modified = true;
        }

        if (
            !pipeline.Stages.Any(s =>
                string.Equals(s.StageKey, "default.closed_lost", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            pipeline.Stages.Add(
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = pipeline.TenantId,
                    PipelineId = pipeline.Id,
                    StageKey = "default.closed_lost",
                    SortOrder = 7,
                    LabelEn = "Closed Lost",
                    LabelAr = "إغلاق خاسر",
                    ProbabilityPercent = 0,
                    StatusCategory = "lost",
                    SlaTargetDays = 0,
                    CanvasX = 2380,
                    CanvasY = 360,
                    PropertiesJson = "{\"allowInboundFromAny\":true}",
                }
            );
            modified = true;
        }

        if (string.IsNullOrWhiteSpace(pipeline.NameAr) || pipeline.NameAr == pipeline.NameEn)
        {
            pipeline.NameAr = "مسار الصفقات القياسي";
            modified = true;
        }

        if (
            string.IsNullOrWhiteSpace(pipeline.TransitionsJson)
            || !pipeline.TransitionsJson.Contains("default.closed_won")
        )
        {
            pipeline.TransitionsJson = BuildDefaultDealPipelineTransitionsJson();
            modified = true;
        }

        var canonicalCoords = new Dictionary<string, (int X, int Y)>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["default.discovery"] = (80, 120),
            ["default.qualification"] = (540, 120),
            ["default.solution_fit"] = (1000, 120),
            ["default.proposal"] = (1460, 120),
            ["default.negotiation"] = (1920, 120),
            ["default.closed_won"] = (2380, 60),
            ["terminal-won"] = (2380, 60),
            ["default.closed_lost"] = (2380, 360),
            ["terminal-lost"] = (2380, 360),
        };

        var canonical = new Dictionary<string, (int Prob, int Sla, string Cat, string? ReqJson)>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["default.discovery"] = (10, 7, "todo", null),
            ["default.qualification"] = (25, 10, "in_progress", null),
            ["default.solution_fit"] = (50, 14, "in_progress", "[\"solutionFitConfirmed\"]"),
            ["default.proposal"] = (75, 14, "in_progress", "[\"canonicalContactId\",\"estimatedAmount\"]"),
            ["default.negotiation"] = (90, 21, "in_progress", "[\"canonicalContactId\",\"targetCloseDate\"]"),
            ["default.closed_won"] = (100, 0, "done", null),
            ["terminal-won"] = (100, 0, "done", null),
            ["default.closed_lost"] = (0, 0, "lost", null),
            ["terminal-lost"] = (0, 0, "lost", null),
        };

        var activeStages = pipeline
            .Stages.Where(s =>
                canonical.ContainsKey(s.StageKey)
                && !s.StageKey.Contains("won", StringComparison.OrdinalIgnoreCase)
                && !s.StageKey.Contains("lost", StringComparison.OrdinalIgnoreCase)
            )
            .ToList();
        var allUniform50OrNull =
            activeStages.Count >= 3
            && activeStages.All(s =>
                !s.ProbabilityPercent.HasValue || s.ProbabilityPercent.Value == 50
            );

        // Check and align stage probabilities and SLAs
        foreach (var stage in pipeline.Stages)
        {
            if (!canonical.TryGetValue(stage.StageKey, out var meta))
            {
                continue;
            }

            if (
                !stage.ProbabilityPercent.HasValue
                || (allUniform50OrNull && stage.ProbabilityPercent.Value != meta.Prob)
            )
            {
                stage.ProbabilityPercent = meta.Prob;
                modified = true;
            }

            if (!stage.SlaTargetDays.HasValue || (meta.Sla > 0 && stage.SlaTargetDays.Value <= 0))
            {
                stage.SlaTargetDays = meta.Sla;
                modified = true;
            }

            if (string.IsNullOrWhiteSpace(stage.StatusCategory))
            {
                stage.StatusCategory = meta.Cat;
                modified = true;
            }

            if (string.IsNullOrWhiteSpace(stage.RequiredExitFieldsJson) && meta.ReqJson != null)
            {
                stage.RequiredExitFieldsJson = meta.ReqJson;
                modified = true;
            }

            if (canonicalCoords.TryGetValue(stage.StageKey, out var coords))
            {
                if (
                    !stage.CanvasX.HasValue
                    || !stage.CanvasY.HasValue
                    || (stage.CanvasX.Value <= 1300 && stage.StageKey == "default.negotiation")
                )
                {
                    stage.CanvasX = coords.X;
                    stage.CanvasY = coords.Y;
                    modified = true;
                }
            }

            if (TryGetCanonicalStageLabelAr(stage.StageKey, out var canonicalAr))
            {
                if (string.IsNullOrWhiteSpace(stage.LabelAr) || stage.LabelAr == stage.LabelEn)
                {
                    stage.LabelAr = canonicalAr;
                    modified = true;
                }
            }
        }

        return modified;
    }
}
