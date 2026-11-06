using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// CRM module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
/// Idempotently seeds the default commercial pipeline and its 5 canonical active stages.
/// </summary>
public partial class CRMModuleSeeder : IModuleSeeder
{
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    /// <summary>
    /// Seeding execution order (100: executes after Identity and Entitlements).
    /// </summary>
    public int Order => 100;

    /// <summary>
    /// Executes idempotent baseline migration and default commercial pipeline seeding.
    /// </summary>
    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        logger.LogInformation("Applying pending CRM migrations...");
        try
        {
            var pending = await context.Database.GetPendingMigrationsAsync(ct);
            if (pending.Any(m => m.Contains("Add_Opportunity_Stage_Gate_Fields", StringComparison.OrdinalIgnoreCase)))
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS crm.crm_sales_activities CASCADE;", ct);
            }
            await context.Database.MigrateAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "CRM migrations warning (tables may already exist): {Message}", ex.Message);
        }

        await EnsureSalesActivitiesTableAsync(context, logger, ct);
        await EnsureSettingsTablesAsync(context, logger, ct);

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await SeedDefaultPipelineAsync(context, logger, tenantId, ct);
            await SeedDefaultTenantSettingsAsync(context, logger, tenantId, ct);
        }

        logger.LogInformation("CRM seeding complete ✅");
    }

    /// <summary>
    /// Idempotently seeds default CrmTenantSettings for a tenant.
    /// </summary>
    public static async Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        await EnsureSettingsTablesAsync(context, logger, ct);
        var targetTenantId = tenantId ?? DevSeedConstants.AhlyTenantId;
        var existing = await context.TenantSettings
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == targetTenantId && !s.IsDeleted, ct);

        if (existing == null)
        {
            logger?.LogInformation("Seeding default CRM tenant settings for tenant {TenantId}...", targetTenantId);
            await context.TenantSettings.AddAsync(new CrmTenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                BaseCurrencyCode = "SAR",
                DefaultDealCurrencyCode = "SAR",
                AutoConvertAmountsToBase = true,
                ShowDualCurrencyBadges = true,
                StageGateStrictness = "strict",
                RequireVerifiedPartyOnProposal = true,
                RequireCloseNotesOnWin = true,
                DefaultLeadSource = "Inbound",
                SlaLeadResponseHours = 4,
                StalledDealThresholdDays = 14,
                CustomFieldsConfigJson = Repositories.CrmSettingsRepository.BuildDefaultGovernanceConfigJson()
            }, ct);
            await context.SaveChangesAsync(ct);
        }
        else if (string.IsNullOrWhiteSpace(existing.CustomFieldsConfigJson))
        {
            existing.CustomFieldsConfigJson = Repositories.CrmSettingsRepository.BuildDefaultGovernanceConfigJson();
            await context.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Idempotently ensures the default commercial pipeline with 5 canonical stages exists for a tenant.
    /// </summary>
    public static async Task SeedDefaultPipelineAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        await EnsureSettingsTablesAsync(context, logger, ct);
        var targetTenantId = tenantId ?? DevSeedConstants.AhlyTenantId;

        var existingPipelines = await context.Pipelines
            .IgnoreQueryFilters()
            .Include(p => p.Stages)
            .Where(p => p.TenantId == targetTenantId && !p.IsDeleted)
            .ToListAsync(ct);

        var existingKeySet = existingPipelines.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var addedAny = false;

        var existingDefault = existingPipelines.FirstOrDefault(p => string.Equals(p.Key, "default", StringComparison.OrdinalIgnoreCase));
        if (existingDefault == null)
        {
            logger?.LogInformation("Seeding default commercial pipeline with 5 canonical stages for tenant {TenantId}...", targetTenantId);
            var pipeline = new CrmPipeline
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                Key = "default",
                EntityType = "deal",
                IsDefault = true,
                NameEn = "Standard Commercial Pipeline",
                NameAr = "مسار الصفقات القياسي",
                TransitionsJson = Repositories.CrmPipelineRepository.BuildDefaultDealPipelineTransitionsJson()
            };

            pipeline.Stages = new List<CrmPipelineStage>
            {
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.discovery", SortOrder = 1, LabelEn = "Discovery", LabelAr = "الاستكشاف", ProbabilityPercent = 10, StatusCategory = "todo", SlaTargetDays = 7 },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.qualification", SortOrder = 2, LabelEn = "Qualification", LabelAr = "التأهيل", ProbabilityPercent = 25, StatusCategory = "in_progress", SlaTargetDays = 10 },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.solution_fit", SortOrder = 3, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", ProbabilityPercent = 50, StatusCategory = "in_progress", SlaTargetDays = 14, RequiredExitFieldsJson = "[\"solutionFitConfirmed\"]" },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.proposal", SortOrder = 4, LabelEn = "Proposal", LabelAr = "تقديم العرض", ProbabilityPercent = 75, StatusCategory = "in_progress", SlaTargetDays = 14, RequiredExitFieldsJson = "[\"partyId\",\"estimatedAmount\"]" },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.negotiation", SortOrder = 5, LabelEn = "Negotiation", LabelAr = "التفاوض", ProbabilityPercent = 90, StatusCategory = "in_progress", SlaTargetDays = 21, RequiredExitFieldsJson = "[\"partyId\",\"targetCloseDate\"]" }
            };

            await context.Pipelines.AddAsync(pipeline, ct);
            existingKeySet.Add("default");
            addedAny = true;
        }
        else if (Repositories.CrmPipelineRepository.EnsureCanonicalDefaultStageMetadata(existingDefault))
        {
            addedAny = true;
        }

        foreach (var seed in Repositories.CrmPipelineRepository.BuildSeedWorkflowCatalog(targetTenantId))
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

    /// <summary>
    /// Executes production baseline seeding followed by development sample data seeding.
    /// </summary>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);
        var devSeeder = serviceProvider.GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s => s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase));
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(serviceProvider, ct);
        }
    }
}
