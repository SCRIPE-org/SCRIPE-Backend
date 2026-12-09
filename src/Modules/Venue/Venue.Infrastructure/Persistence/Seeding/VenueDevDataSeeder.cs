using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for the sovereign Venue module.
/// Seeds multi-facility sites, schedulable resources (FIFA pitches, panoramic padel courts,
/// Olympic pools, squash courts, running tracks), availability windows, multi-state reservations,
/// active checkout holds, and maintenance blackouts.
/// </summary>
public partial class VenueDevDataSeeder : IModuleDevDataSeeder
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public int Order => 50;

    /// <summary>
    /// Seeds deterministic Venue development data idempotently across all demo tenants.
    /// </summary>
    /// <param name="serviceProvider">Root service provider.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous Venue development seeding operation.</returns>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("VenueDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VenueDbContext>();
        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        var scripeTenant = tenantResolver is not null
            ? await tenantResolver.GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, ct)
            : null;
        var scripeTenantId = scripeTenant?.Id;

        var resourceMap = await SeedResourceHierarchyAsync(context, scripeTenantId, ct);

        await SeedReservationsAsync(context, resourceMap, logger, ct);
        await SeedExpandedReservationsAsync(context, resourceMap, scripeTenantId, logger, ct);
        if (scripeTenantId.HasValue)
        {
            await SeedScripeDemoReservationsAsync(
                context,
                scripeTenantId.Value,
                resourceMap,
                logger,
                ct
            );
        }
        else
        {
            logger.LogInformation(
                "Skipping SCRIPE demo Venue reservations: internal tenant not resolved."
            );
        }

        await SeedBlackoutsAndMaintenanceAsync(context, resourceMap, logger, ct);
        await SeedAhlyCommercialModeReservationsAsync(context, resourceMap, logger, ct);

        logger.LogInformation(
            "Venue multi-facility, multi-resource, multi-state dev data seeding complete ✅"
        );
    }
}
