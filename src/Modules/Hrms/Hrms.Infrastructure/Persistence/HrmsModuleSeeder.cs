using System.Globalization;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
/// Hrms module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
///
/// To add custom seeding logic:
///   1. Create seeder classes in the Seeding/ folder
///   2. Call them from SeedAsync() below
///   3. No changes needed in Program.cs — it's fully auto-wired!
/// </summary>
public class HrmsModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Hrms";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("HrmsSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();

        if (context.Database.IsRelational())
        {
            logger.LogInformation("Applying pending Hrms migrations...");
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }

        var sequenceGenerator = scope.ServiceProvider.GetService<ISequenceGenerator>();
        if (sequenceGenerator is not null)
        {
            await EnsureEmployeeSequenceFloorsAsync(context, sequenceGenerator, ct);
        }

        logger.LogInformation("Hrms seeding complete");
    }

    private static async Task EnsureEmployeeSequenceFloorsAsync(
        HrmsDbContext context,
        ISequenceGenerator sequenceGenerator,
        CancellationToken ct
    )
    {
        var employeeCodes = await context
            .StaffMembers.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId.HasValue && s.EmployeeCode.StartsWith("EMP-"))
            .Select(s => new { TenantId = s.TenantId!.Value, s.EmployeeCode })
            .ToListAsync(ct);

        var tenantMaxMap = new Dictionary<Guid, long>();
        foreach (var item in employeeCodes)
        {
            var suffix = item.EmployeeCode.AsSpan(4);
            if (
                suffix.Length == 6
                && long.TryParse(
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
                "hrms-employee",
                floor,
                SequenceResetPeriod.None,
                ct
            );
        }
    }
}
