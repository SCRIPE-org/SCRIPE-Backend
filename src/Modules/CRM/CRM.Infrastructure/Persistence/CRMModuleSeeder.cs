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
public class CRMModuleSeeder : IModuleSeeder
{
    public string ModuleName => "CRM";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        logger.LogInformation("Applying pending CRM migrations...");
        try
        {
            await context.Database.MigrateAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "CRM migrations warning (tables may already exist): {Message}", ex.Message);
        }

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await SeedDefaultPipelineAsync(context, logger, tenantId, ct);
        }

        logger.LogInformation("CRM seeding complete ✅");
    }

    public static async Task SeedDefaultPipelineAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        var targetTenantId = tenantId ?? DevSeedConstants.AhlyTenantId;

        var existingPipeline = await context.Pipelines
            .IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == targetTenantId && p.Key == "default", ct);

        if (existingPipeline == null)
        {
            logger?.LogInformation("Seeding default commercial pipeline with 5 canonical stages for tenant {TenantId}...", targetTenantId);
            var pipeline = new CrmPipeline
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                Key = "default",
                NameEn = "Standard Commercial Pipeline",
                NameAr = "مسار الصفقات القياسي"
            };

            pipeline.Stages = new List<CrmPipelineStage>
            {
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.discovery", SortOrder = 1, LabelEn = "Discovery", LabelAr = "الاستكشاف", ProbabilityPercent = null },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.qualification", SortOrder = 2, LabelEn = "Qualification", LabelAr = "التأهيل", ProbabilityPercent = null },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.solution_fit", SortOrder = 3, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", ProbabilityPercent = null },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.proposal", SortOrder = 4, LabelEn = "Proposal", LabelAr = "تقديم العرض", ProbabilityPercent = null },
                new() { Id = Guid.NewGuid(), TenantId = targetTenantId, PipelineId = pipeline.Id, StageKey = "default.negotiation", SortOrder = 5, LabelEn = "Negotiation", LabelAr = "التفاوض", ProbabilityPercent = null }
            };

            await context.Pipelines.AddAsync(pipeline, ct);
            await context.SaveChangesAsync(ct);
        }
    }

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
