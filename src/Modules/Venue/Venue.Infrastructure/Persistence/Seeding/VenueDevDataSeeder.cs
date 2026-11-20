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

        var resourceMap = await SeedResourceHierarchyAsync(context, ct);

        await SeedReservationsAsync(context, resourceMap, logger, ct);
        await SeedExpandedReservationsAsync(context, resourceMap, logger, ct);
        await SeedScripeDemoReservationsAsync(context, resourceMap, logger, ct);
        await SeedBlackoutsAndMaintenanceAsync(context, resourceMap, logger, ct);

        logger.LogInformation(
            "Venue multi-facility, multi-resource, multi-state dev data seeding complete ✅"
        );
    }
}
