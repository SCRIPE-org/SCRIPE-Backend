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
    /// <summary>
    /// Idempotently ensures the default commercial pipeline with 5 canonical stages and the 8-workflow catalog exist for a tenant.
    /// </summary>
    public static async Task SeedDefaultPipelinesAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var existingPipelines = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .Where(p => p.TenantId == tenantId && !p.IsDeleted)
            .ToListAsync(ct);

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

        foreach (var seed in CrmPipelineSeedCatalog.BuildSeedWorkflowCatalog(tenantId))
        {
            if (!existingKeySet.Contains(seed.Key))
            {
                await context.Pipelines.AddAsync(seed, ct);
                existingKeySet.Add(seed.Key);
                addedAny = true;
            }
        }

        if (addedAny)
        {
            await context.SaveChangesAsync(ct);
        }
    }
}
