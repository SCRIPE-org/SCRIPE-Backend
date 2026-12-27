using AstraFlow.Assertions;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Seeding;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Contacts.Application.Tests.Seeding;

/// <summary>
/// Verifies idempotent development seeding of SCRIPE internal demo contacts and tenant usage
/// metrics in <see cref="ContactsDevDataSeeder"/>.
/// </summary>
public sealed class ScripeInternalContactDevDataSeederTests
{
    /// <summary>
    /// Ensures running <see cref="ContactsDevDataSeeder.SeedDevAsync"/> twice provisions all
    /// deterministic SCRIPE demo organizations and contacts with zero duplicates and accurate usage.
    /// </summary>
    /// <returns>A task representing the asynchronous Contacts development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeDemoContactsAndUsageIdempotently()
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

        var dbName = $"ScripeContactDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerContactsDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenantResolver);
        services.AddScoped<ContactsDbContext>(_ => new SqlServerContactsDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new ContactsDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = new SqlServerContactsDbContext(options, new DatabaseOptions());

        var contacts = await verifyCtx
            .Contacts.IgnoreQueryFilters()
            .Where(p => p.TenantId == scripeId && !p.IsDeleted)
            .ToListAsync();

        Guid[] expectedIds =
        [
            DevSeedConstants.GetScripeDemoClubOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoAcademyOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoResortOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoHeritageClubOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoDeltaGymOrgContactId(scripeId),
            DevSeedConstants.GetScripeDemoDirectorContactId(scripeId),
            DevSeedConstants.GetScripeDemoOpsLeadContactId(scripeId),
            DevSeedConstants.GetScripeDemoCoachContactId(scripeId),
        ];
        contacts.Should().HaveCount(expectedIds.Length);
        contacts.Select(p => p.DisplayName).Distinct().Should().HaveCount(expectedIds.Length);
        contacts
            .Select(p => p.Id)
            .OrderBy(id => id)
            .Should()
            .BeEquivalentTo(expectedIds.OrderBy(id => id).ToArray());

        var usage = await verifyCtx
            .ContactTenantUsages.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.TenantId == scripeId);
        usage.Should().NotBeNull();
        usage!.Used.Should().Be(contacts.Count);
    }
}
