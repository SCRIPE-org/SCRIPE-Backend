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
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    /// <summary>
    /// Seeding execution order (100: executes after Identity and Entitlements).
    /// </summary>
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    /// <summary>
    /// Executes idempotent baseline migration and default commercial pipeline seeding.
    /// </summary>
    /// <param name="serviceProvider">Scoped service provider.</param>
    /// <param name="ct">Cancellation token.</param>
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

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await SeedDefaultPipelineAsync(context, logger, tenantId, ct);
        }

        logger.LogInformation("CRM seeding complete ✅");
    }

    /// <summary>
    /// Idempotently ensures the crm.crm_sales_activities table and indexes exist on PostgreSQL databases.
    /// </summary>
    public static async Task EnsureSalesActivitiesTableAsync(
        CRMDbContext context,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        if (!context.Database.IsRelational())
        {
            return;
        }

        var providerName = context.Database.ProviderName ?? string.Empty;
        if (!providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        const string sql = """
            CREATE SCHEMA IF NOT EXISTS crm;

            CREATE TABLE IF NOT EXISTS crm.crm_sales_activities (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                lead_id uuid,
                account_id uuid,
                opportunity_id uuid,
                party_id uuid,
                activity_kind integer NOT NULL,
                summary character varying(500) NOT NULL,
                body_text character varying(4000),
                metadata_json character varying(4000),
                work_item_ref_id uuid,
                communication_ref_id uuid,
                contains_pii boolean NOT NULL DEFAULT false,
                actor_user_id uuid,
                actor_display_snapshot character varying(200) NOT NULL,
                occurred_at_utc timestamp with time zone NOT NULL,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_sales_activities PRIMARY KEY (id),
                CONSTRAINT fk_crm_sales_activities_crm_leads_lead_id FOREIGN KEY (lead_id) REFERENCES crm.crm_leads (id) ON DELETE RESTRICT,
                CONSTRAINT fk_crm_sales_activities_crm_account_party_refs_account_id FOREIGN KEY (account_id) REFERENCES crm.crm_account_party_refs (id) ON DELETE RESTRICT,
                CONSTRAINT fk_crm_sales_activities_crm_opportunities_opportunity_id FOREIGN KEY (opportunity_id) REFERENCES crm.crm_opportunities (id) ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id ON crm.crm_sales_activities (tenant_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_lead_id ON crm.crm_sales_activities (tenant_id, lead_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_account_id ON crm.crm_sales_activities (tenant_id, account_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_opportunity_id ON crm.crm_sales_activities (tenant_id, opportunity_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_occurred_at_utc ON crm.crm_sales_activities (tenant_id, occurred_at_utc);
            """;

        try
        {
            await context.Database.ExecuteSqlRawAsync(sql, ct);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Could not ensure crm.crm_sales_activities schema/table: {Message}", ex.Message);
        }
    }

    /// <summary>
    /// Idempotently ensures the default commercial pipeline with 5 canonical stages exists for a tenant.
    /// </summary>
    /// <param name="context">CRM database context.</param>
    /// <param name="logger">Optional logger instance.</param>
    /// <param name="tenantId">Target tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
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
