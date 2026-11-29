using System.Text.Json;
using System.Text.Json.Nodes;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent seeder for default CRM Deal and Lead workflow pipelines per tenant.
/// </summary>
public static class CrmPipelineSeeder
{
    private static readonly HashSet<string> LegacyInstantBackwardTransitionIds = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "tr-deal-qual-disc",
        "tr-deal-neg-prop",
        "tr-ft-2-1",
    };

    /// <summary>
    /// Idempotently ensures the default commercial pipeline with 5 canonical stages and the 8-workflow catalog exist for a tenant.
    /// </summary>
    public static Task SeedDefaultPipelinesAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => SeedDefaultPipelinesBatchAsync(context, logger, [tenantId], ct);

    /// <summary>
    /// Batch-idempotently ensures the default commercial pipeline with 5 canonical stages and the 8-workflow catalog exist for a page of tenants.
    /// </summary>
    public static async Task SeedDefaultPipelinesBatchAsync(
        CRMDbContext context,
        ILogger? logger,
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
        {
            return;
        }

        // Chunk at 200 to stay safely below Oracle's 1,000-element IN(...) limit.
        foreach (var chunk in tenantIds.Chunk(200))
        {
            var chunkIds = chunk.Distinct().ToArray();
            var existingPipelinesList = await context
                .Pipelines.IgnoreQueryFilters()
                .Where(p =>
                    p.TenantId.HasValue && chunkIds.Contains(p.TenantId.Value) && !p.IsDeleted
                )
                .ToListAsync(ct);

            if (existingPipelinesList.Count > 0)
            {
                var pipelineIds = existingPipelinesList.Select(p => p.Id).ToArray();
                foreach (var idChunk in pipelineIds.Chunk(500))
                {
                    await context
                        .PipelineStages.IgnoreQueryFilters()
                        .Where(s => idChunk.Contains(s.PipelineId))
                        .LoadAsync(ct);
                }
            }

            var existingByTenant = existingPipelinesList
                .GroupBy(p => p.TenantId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            var addedAny = false;
            foreach (var tenantId in chunkIds)
            {
                var existingPipelines = existingByTenant.TryGetValue(tenantId, out var list)
                    ? list
                    : [];

                if (
                    await SyncTenantPipelinesAsync(context, logger, tenantId, existingPipelines, ct)
                )
                {
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                await context.SaveChangesAsync(ct);
            }
        }
    }

    private static async Task<bool> SyncTenantPipelinesAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        List<CrmPipeline> existingPipelines,
        CancellationToken ct
    )
    {
        var existingKeySet = existingPipelines
            .Select(p => p.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var addedAny = false;

        var existingDefault = existingPipelines.FirstOrDefault(p =>
            string.Equals(p.Key, "default", StringComparison.OrdinalIgnoreCase)
        );
        if (existingDefault == null)
        {
            logger?.LogInformation(
                "Seeding default commercial pipeline with 5 canonical stages for tenant {TenantId}...",
                tenantId
            );
            var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(tenantId);
            await context.Pipelines.AddAsync(pipeline, ct);
            existingKeySet.Add("default");
            addedAny = true;
        }
        else if (CrmPipelineSeedCatalog.EnsureCanonicalDefaultStageMetadata(existingDefault))
        {
            addedAny = true;
        }

        var existingLeadDefault = existingPipelines.FirstOrDefault(p =>
            string.Equals(p.Key, "lead.default", StringComparison.OrdinalIgnoreCase)
        );
        if (existingLeadDefault != null)
        {
            var disqStage = existingLeadDefault.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, "lead.disqualified", StringComparison.OrdinalIgnoreCase)
            );
            if (
                disqStage != null
                && (
                    !string.Equals(
                        disqStage.StatusCategory,
                        "lost",
                        StringComparison.OrdinalIgnoreCase
                    ) || string.IsNullOrWhiteSpace(disqStage.RequiredExitFieldsJson)
                )
            )
            {
                disqStage.StatusCategory = "lost";
                disqStage.RequiredExitFieldsJson = "[\"disqualificationReasonCode\"]";
                addedAny = true;
            }
            if (
                string.IsNullOrWhiteSpace(existingLeadDefault.TransitionsJson)
                || existingLeadDefault.TransitionsJson == "[]"
            )
            {
                var seedLead = CrmPipelineSeedCatalog
                    .BuildLeadWorkflowCatalog(tenantId)
                    .FirstOrDefault(p =>
                        string.Equals(p.Key, "lead.default", StringComparison.OrdinalIgnoreCase)
                    );
                if (seedLead != null && !string.IsNullOrWhiteSpace(seedLead.TransitionsJson))
                {
                    existingLeadDefault.TransitionsJson = seedLead.TransitionsJson;
                    addedAny = true;
                }
            }

            var leadIdx = 0;
            foreach (var stg in existingLeadDefault.Stages.OrderBy(s => s.SortOrder))
            {
                if (!stg.CanvasX.HasValue || !stg.CanvasY.HasValue || stg.CanvasX.Value < 300)
                {
                    if (
                        string.Equals(
                            stg.StatusCategory,
                            "lost",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        stg.CanvasX = 80 + (3 * 460);
                        stg.CanvasY = 360;
                    }
                    else if (
                        string.Equals(
                            stg.StatusCategory,
                            "done",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        stg.CanvasX = 80 + (3 * 460);
                        stg.CanvasY = 60;
                    }
                    else
                    {
                        stg.CanvasX = 80 + (leadIdx * 460);
                        stg.CanvasY = 120;
                        leadIdx++;
                    }
                    addedAny = true;
                }
            }
        }

        foreach (var seed in CrmPipelineSeedCatalog.BuildSeedWorkflowCatalog(tenantId))
        {
            if (!existingKeySet.Contains(seed.Key))
            {
                await context.Pipelines.AddAsync(seed, ct);
                existingKeySet.Add(seed.Key);
                addedAny = true;
            }
        }

        // Ensure all existing pipelines and stages have canonical Arabic names, labels, and instant backward rules
        foreach (var existing in existingPipelines)
        {
            if (SyncLegacyBackwardTransitions(existing))
            {
                addedAny = true;
            }

            if (
                CrmPipelineSeedCatalog.TryGetCanonicalPipelineNameAr(
                    existing.Key,
                    out var canonPipeNameAr
                )
            )
            {
                if (
                    string.IsNullOrWhiteSpace(existing.NameAr)
                    || existing.NameAr == existing.NameEn
                )
                {
                    existing.NameAr = canonPipeNameAr;
                    addedAny = true;
                }
            }

            foreach (var stg in existing.Stages)
            {
                if (
                    CrmPipelineSeedCatalog.TryGetCanonicalStageLabelAr(
                        stg.StageKey,
                        out var canonStgLabelAr
                    )
                )
                {
                    if (string.IsNullOrWhiteSpace(stg.LabelAr) || stg.LabelAr == stg.LabelEn)
                    {
                        stg.LabelAr = canonStgLabelAr;
                        addedAny = true;
                    }
                }
            }
        }

        return addedAny;
    }

    /// <summary>
    /// Idempotently aligns legacy seeded backward deal transitions so instant Kanban rollback skips the comment modal.
    /// </summary>
    internal static bool SyncLegacyBackwardTransitions(CrmPipeline pipeline)
    {
        var isTarget =
            string.Equals(pipeline.Key, "default", StringComparison.OrdinalIgnoreCase)
            || string.Equals(pipeline.Key, "deal.fast_track", StringComparison.OrdinalIgnoreCase);
        if (!isTarget || string.IsNullOrWhiteSpace(pipeline.TransitionsJson))
        {
            return false;
        }

        try
        {
            if (JsonNode.Parse(pipeline.TransitionsJson) is not JsonArray arr)
            {
                return false;
            }

            var modified = false;
            foreach (var trObj in arr.OfType<JsonObject>())
            {
                if (
                    trObj["id"] is not JsonValue idVal
                    || !idVal.TryGetValue<string>(out var trId)
                    || !LegacyInstantBackwardTransitionIds.Contains(trId)
                )
                {
                    continue;
                }

                if (
                    trObj["rules"] is JsonObject rulesObj
                    && rulesObj["promptForComment"] is JsonValue pfcVal
                    && pfcVal.TryGetValue<bool>(out var promptForComment)
                    && promptForComment
                )
                {
                    rulesObj["promptForComment"] = false;
                    modified = true;
                }
            }

            if (!modified)
            {
                return false;
            }
            pipeline.TransitionsJson = arr.ToJsonString();
            pipeline.AdvanceRowVersion();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
