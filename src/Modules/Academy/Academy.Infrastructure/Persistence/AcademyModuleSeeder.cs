using System.Globalization;
using Academy.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// Academy module seeder — registered via DI, invoked by the CLI seed runner.
/// Ensures durable Core sequence floors match any pre-existing athlete membership numbers.
/// </summary>
public class AcademyModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Academy";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("AcademySeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AcademyDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Academy migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        var sequenceGenerator = scope.ServiceProvider.GetService<ISequenceGenerator>();
        if (sequenceGenerator is not null)
        {
            await EnsureAthleteSequenceFloorsAsync(context, sequenceGenerator, ct);
        }

        logger.LogInformation("Academy seeding complete");
    }

    public Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default) =>
        SeedAsync(serviceProvider, ct);

    private static async Task EnsureAthleteSequenceFloorsAsync(
        AcademyDbContext context,
        ISequenceGenerator sequenceGenerator,
        CancellationToken ct
    )
    {
        var tenantMaxMap = new Dictionary<Guid, long>();

        var legacySequences = await context.AthleteNumberSequences.AsNoTracking().ToListAsync(ct);

        foreach (var seq in legacySequences)
        {
            if (seq.TenantId != Guid.Empty && seq.LastNumber > 0)
            {
                tenantMaxMap[seq.TenantId] = Math.Max(
                    tenantMaxMap.GetValueOrDefault(seq.TenantId),
                    seq.LastNumber
                );
            }
        }

        var athleteNumbers = await context
            .Athletes.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId.HasValue && a.MembershipNumber.StartsWith("ATH-"))
            .Select(a => new { TenantId = a.TenantId!.Value, a.MembershipNumber })
            .ToListAsync(ct);

        foreach (var item in athleteNumbers)
        {
            var suffix = item.MembershipNumber.AsSpan(4);
            if (
                long.TryParse(
                    suffix,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsed
                )
                && parsed > 0
            )
            {
                tenantMaxMap[item.TenantId] = Math.Max(
                    tenantMaxMap.GetValueOrDefault(item.TenantId),
                    parsed
                );
            }
        }

        foreach (var (tenantId, floor) in tenantMaxMap)
        {
            await sequenceGenerator.EnsureFloorAsync(
                tenantId,
                AthleteNumberGenerator.SequenceKey,
                floor,
                SequenceResetPeriod.None,
                ct
            );
        }
    }
}
