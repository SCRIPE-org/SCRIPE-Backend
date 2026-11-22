using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Seeding;

namespace PartyKernel.Application.Tests.Seeding;

/// <summary>
/// Verifies idempotent development seeding of SCRIPE internal demo parties and tenant usage
/// metrics in <see cref="PartyKernelDevDataSeeder"/>.
/// </summary>
public sealed class ScripeInternalPartyDevDataSeederTests
{
    /// <summary>
    /// Ensures running <see cref="PartyKernelDevDataSeeder.SeedDevAsync"/> twice provisions all
    /// deterministic SCRIPE demo organizations and contacts with zero duplicates and accurate usage.
    /// </summary>
    /// <returns>A task representing the asynchronous PartyKernel development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeDemoPartiesAndUsageIdempotently()
    {
        var scripeId = Guid.NewGuid();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    scripeId,
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    IsInternal: true,
                    CountryCode: InternalTenantConstants.ScripeCountryCode
                )
            );

        var dbName = $"ScripePartyDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerPartyKernelDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenantResolver);
        services.AddScoped<PartyKernelDbContext>(_ => new SqlServerPartyKernelDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new PartyKernelDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = new SqlServerPartyKernelDbContext(
            options,
            new DatabaseOptions()
        );

        var parties = await verifyCtx
            .Parties.IgnoreQueryFilters()
            .Where(p => p.TenantId == scripeId && !p.IsDeleted)
            .ToListAsync();

        Guid[] expectedIds =
        [
            DevSeedConstants.GetScripeDemoClubOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoFederationOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoAcademyOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoResortOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoHeritageClubOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoDeltaGymOrgPartyId(scripeId),
            DevSeedConstants.GetScripeDemoDirectorPartyId(scripeId),
            DevSeedConstants.GetScripeDemoOpsLeadPartyId(scripeId),
            DevSeedConstants.GetScripeDemoCoachPartyId(scripeId),
        ];
        parties.Should().HaveCount(expectedIds.Length);
        parties.Select(p => p.DisplayName).Distinct().Should().HaveCount(expectedIds.Length);
        parties
            .Select(p => p.Id)
            .OrderBy(id => id)
            .Should()
            .BeEquivalentTo(expectedIds.OrderBy(id => id).ToArray());

        var usage = await verifyCtx
            .PartyTenantUsages.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.TenantId == scripeId);
        usage.Should().NotBeNull();
        usage!.Used.Should().Be(parties.Count);
    }
}
