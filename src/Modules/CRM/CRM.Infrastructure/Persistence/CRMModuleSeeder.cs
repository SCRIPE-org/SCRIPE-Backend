using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Infrastructure;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// CRM module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
/// Idempotently seeds the default commercial pipeline, canonical workflow catalog, and tenant settings
/// for all provisioned tenants resolved dynamically via <see cref="ITenantInfoResolver"/>.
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
    public int Order => 100;

    /// <summary>
    /// Executes idempotent baseline migration and default commercial pipeline + settings seeding.
    /// </summary>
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
            logger.LogWarning(
                ex,
                "CRM migrations warning (tables may already exist): {Message}",
                ex.Message
            );
        }

        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        if (tenantResolver != null)
        {
            var tenants = await tenantResolver.SearchAsync(null, 1000, ct);
            foreach (var tenant in tenants)
            {
                await CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenant.Id, ct);
                await CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(
                    context,
                    logger,
                    tenant.Id,
                    ct
                );
            }
        }

        logger.LogInformation("CRM seeding complete ✅");
    }

    /// <summary>
    /// Idempotently seeds default <see cref="CRM.Domain.Entities.CrmTenantSettings"/> for a tenant.
    /// </summary>
    public static Task SeedDefaultTenantSettingsAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmSettingsSeeder.SeedDefaultTenantSettingsAsync(context, logger, tenantId, ct);

    /// <summary>
    /// Idempotently ensures the default commercial pipeline and canonical workflow catalog exist for a tenant.
    /// </summary>
    public static Task SeedDefaultPipelineAsync(
        CRMDbContext context,
        ILogger? logger,
        Guid tenantId,
        CancellationToken ct = default
    ) => CrmPipelineSeeder.SeedDefaultPipelinesAsync(context, logger, tenantId, ct);

    /// <summary>
    /// Executes production baseline seeding followed by development sample data seeding.
    /// </summary>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);
        var devSeeder = serviceProvider
            .GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(serviceProvider, ct);
        }
    }
}
