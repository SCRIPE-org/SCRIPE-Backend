using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Seeding;

namespace API.UnitTests.Seeding;

/// <summary>
/// Verifies idempotent development seeding of SCRIPE internal organization hierarchy and
/// commercial club boundary preservation in <see cref="OrganizationCoreDevDataSeeder"/>.
/// </summary>
public sealed class ScripeInternalOrganizationDevDataSeederTests
{
    /// <summary>
    /// Ensures running <see cref="OrganizationCoreDevDataSeeder.SeedDevAsync"/> twice provisions
    /// the deterministic SCRIPE HQ legal entity, branch, demo site, department, and team without
    /// duplicates while keeping <see cref="DevSeedConstants.AllTenantIds"/> scoped to six clubs.
    /// </summary>
    /// <returns>A task representing the asynchronous OrganizationCore development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeOrganizationHierarchyIdempotently_AndKeepsSixCommercialClubs()
    {
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(InternalTenantConstants.ScripeTenantId);

        var dbName = $"ScripeOrgDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerOrganizationCoreDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<OrganizationCoreDbContext>(_ => new SqlServerOrganizationCoreDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new OrganizationCoreDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = new SqlServerOrganizationCoreDbContext(
            options,
            new DatabaseOptions()
        );
        var scripeId = InternalTenantConstants.ScripeTenantId;

        var legalEntities = await verifyCtx
            .LegalEntities.IgnoreQueryFilters()
            .Where(l => l.TenantId == scripeId && !l.IsDeleted)
            .ToListAsync();
        legalEntities.Should().HaveCount(1);
        legalEntities[0].Name.Should().Be("SCRIPE Sports Technology SAE");

        var branches = await verifyCtx
            .Branches.IgnoreQueryFilters()
            .Where(b => b.TenantId == scripeId && !b.IsDeleted)
            .ToListAsync();
        branches.Should().HaveCount(1);
        branches[0].TimeZone.Should().Be(InternalTenantConstants.ScripeTimeZone);

        var sites = await verifyCtx
            .Sites.IgnoreQueryFilters()
            .Where(s => s.TenantId == scripeId && !s.IsDeleted)
            .ToListAsync();
        sites.Should().HaveCount(1);
        sites[0].Id.Should().Be(DevSeedConstants.ScripeDemoSiteId);

        var departments = await verifyCtx
            .Departments.IgnoreQueryFilters()
            .Where(d => d.TenantId == scripeId && !d.IsDeleted)
            .ToListAsync();
        departments.Should().HaveCount(1);

        var teams = await verifyCtx
            .Teams.IgnoreQueryFilters()
            .Where(t => t.TenantId == scripeId && !t.IsDeleted)
            .ToListAsync();
        teams.Should().HaveCount(1);
    }
}
