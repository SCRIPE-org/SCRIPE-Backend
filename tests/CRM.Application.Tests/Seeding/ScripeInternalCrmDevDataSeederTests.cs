using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace CRM.Application.Tests.Seeding;

/// <summary>
/// Verifies idempotent development CRM dogfooding seeding for the SCRIPE internal tenant
/// in <c>EGP</c> without altering the commercial six-club invariants in <see cref="DevSeedConstants.AllTenantIds"/>.
/// </summary>
public sealed class ScripeInternalCrmDevDataSeederTests
{
    private static void RegisterScripeResolvers(
        ServiceCollection services,
        Guid scripeId,
        Guid scripeAdminId
    )
    {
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

        var adminEmailResolver = Substitute.For<ITenantAdminEmailResolver>();
        adminEmailResolver
            .ResolveAsync(scripeId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantAdminContact(
                    InternalTenantConstants.DefaultScripeTenantAdminEmail,
                    "SCRIPE Admin",
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    scripeAdminId
                )
            );

        services.AddSingleton(tenantResolver);
        services.AddSingleton(adminEmailResolver);
    }

    /// <summary>
    /// Ensures running <see cref="CRMDevDataSeeder.SeedDevAsync"/> twice populates SCRIPE internal
    /// CRM pipelines, EGP settings, accounts, contacts, leads, deals, stage history, and activities
    /// with zero duplicates and leaves <see cref="DevSeedConstants.AllTenantIds"/> untouched.
    /// </summary>
    /// <returns>A task representing the asynchronous CRM development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeEgpDogfoodingRecordsIdempotently_OutsideAllTenantIds()
    {
        var scripeId = Guid.NewGuid();
        var scripeAdminId = Guid.NewGuid();
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(scripeId);

        var dbName = $"ScripeCrmDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        RegisterScripeResolvers(services, scripeId, scripeAdminId);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMDevDataSeeder();

        await seeder.SeedDevAsync(sp);

        int firstAccounts;
        int firstContacts;
        int firstLeads;
        int firstOpps;
        int firstHistory;
        int firstActivities;

        await using (var firstVerify = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            var settings = await firstVerify
                .TenantSettings.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TenantId == scripeId && !s.IsDeleted);
            settings.Should().NotBeNull();
            settings!.BaseCurrencyCode.Should().Be(InternalTenantConstants.ScripeCurrencyCode);
            settings
                .DefaultDealCurrencyCode.Should()
                .Be(InternalTenantConstants.ScripeCurrencyCode);

            var pipeline = await firstVerify
                .Pipelines.IgnoreQueryFilters()
                .Include(p => p.Stages)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.TenantId == scripeId && p.Key == "default");
            pipeline.Should().NotBeNull();
            pipeline!.Stages.Should().HaveCountGreaterThanOrEqualTo(5);

            var accounts = await firstVerify
                .AccountPartyRefs.IgnoreQueryFilters()
                .Where(a => a.TenantId == scripeId && !a.IsDeleted)
                .ToListAsync();
            var contacts = await firstVerify
                .ContactPartyRefs.IgnoreQueryFilters()
                .Where(c => c.TenantId == scripeId && !c.IsDeleted)
                .ToListAsync();
            var leads = await firstVerify
                .Leads.IgnoreQueryFilters()
                .Where(l => l.TenantId == scripeId && !l.IsDeleted)
                .ToListAsync();
            var opps = await firstVerify
                .Opportunities.IgnoreQueryFilters()
                .Where(o => o.TenantId == scripeId && !o.IsDeleted)
                .ToListAsync();
            var history = await firstVerify
                .OpportunityStageHistory.IgnoreQueryFilters()
                .Where(h => h.TenantId == scripeId && !h.IsDeleted)
                .ToListAsync();
            var activities = await firstVerify
                .SalesActivities.IgnoreQueryFilters()
                .Where(a => a.TenantId == scripeId && !a.IsDeleted)
                .ToListAsync();

            accounts.Should().HaveCountGreaterThanOrEqualTo(6);
            accounts.Select(a => a.PartyId).Distinct().Should().HaveCountGreaterThanOrEqualTo(6);
            contacts.Should().NotBeEmpty();
            leads.Should().HaveCountGreaterThanOrEqualTo(5);
            leads.Should().OnlyContain(l => l.Currency == "EGP");
            leads
                .Select(l => l.Status)
                .Should()
                .Contain([
                    LeadStatus.New,
                    LeadStatus.Working,
                    LeadStatus.Qualified,
                    LeadStatus.Converted,
                    LeadStatus.Disqualified,
                ]);

            opps.Should().HaveCount(6);
            opps.Should().OnlyContain(o => o.CurrencyCode == "EGP");
            opps.Should().OnlyContain(o => o.AccountId.HasValue && o.PartyId.HasValue);
            opps.Select(o => o.AccountId!.Value).Distinct().Should().HaveCount(opps.Count);
            opps.Select(o => o.PartyId!.Value).Distinct().Should().HaveCount(opps.Count);
            var accountsById = accounts.ToDictionary(a => a.Id);
            foreach (var opp in opps)
            {
                accountsById.Should().ContainKey(opp.AccountId!.Value);
                accountsById[opp.AccountId!.Value].PartyId.Should().Be(opp.PartyId!.Value);
            }
            opps.Select(o => o.Status)
                .Should()
                .Contain([OpportunityStatus.Open, OpportunityStatus.Won, OpportunityStatus.Lost]);
            history.Should().NotBeEmpty();
            activities.Should().NotBeEmpty();

            var redSeaOpp = opps.Single(o =>
                o.Title.StartsWith("Red Sea Resorts", StringComparison.Ordinal)
            );
            var redSeaActivity = activities.Single(a => a.OpportunityId == redSeaOpp.Id);
            redSeaActivity.AccountId.Should().Be(redSeaOpp.AccountId);
            redSeaActivity.PartyId.Should().Be(redSeaOpp.PartyId);

            firstAccounts = accounts.Count;
            firstContacts = contacts.Count;
            firstLeads = leads.Count;
            firstOpps = opps.Count;
            firstHistory = history.Count;
            firstActivities = activities.Count;
        }

        // Second execution must be 100% idempotent with zero duplicate records.
        await seeder.SeedDevAsync(sp);

        await using var secondVerify = new SqlServerCRMDbContext(options, new DatabaseOptions());
        var id = scripeId;
        (await secondVerify.AccountPartyRefs.IgnoreQueryFilters().CountAsync(a => a.TenantId == id))
            .Should()
            .Be(firstAccounts);
        (await secondVerify.ContactPartyRefs.IgnoreQueryFilters().CountAsync(c => c.TenantId == id))
            .Should()
            .Be(firstContacts);
        (await secondVerify.Leads.IgnoreQueryFilters().CountAsync(l => l.TenantId == id))
            .Should()
            .Be(firstLeads);
        (await secondVerify.Opportunities.IgnoreQueryFilters().CountAsync(o => o.TenantId == id))
            .Should()
            .Be(firstOpps);
        (
            await secondVerify
                .OpportunityStageHistory.IgnoreQueryFilters()
                .CountAsync(h => h.TenantId == id)
        )
            .Should()
            .Be(firstHistory);
        (await secondVerify.SalesActivities.IgnoreQueryFilters().CountAsync(a => a.TenantId == id))
            .Should()
            .Be(firstActivities);
    }

    /// <summary>
    /// Ensures pre-existing SCRIPE opportunities and activities that still point to the shared
    /// club or federation account are healed idempotently onto their distinct accounts when
    /// <see cref="CRMDevDataSeeder.SeedDevAsync"/> reruns.
    /// </summary>
    /// <returns>A task representing the asynchronous healing and idempotency verification.</returns>
    [Fact]
    public async Task SeedDevAsync_HealsLegacyScripeOpportunitiesPointingToSharedClubAccount_Idempotently()
    {
        var scripeId = Guid.NewGuid();
        var scripeAdminId = Guid.NewGuid();
        var dbName = $"ScripeCrmHeal_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        RegisterScripeResolvers(services, scripeId, scripeAdminId);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMDevDataSeeder();

        await seeder.SeedDevAsync(sp);

        var legacyClubAccountId = DevSeedConstants.CreateDeterministicGuid(
            scripeId,
            "CrmAccountPartyRef",
            1
        );
        var legacyFedAccountId = DevSeedConstants.CreateDeterministicGuid(
            scripeId,
            "CrmAccountPartyRef",
            2
        );

        await using (var staleCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            var staleOpps = await staleCtx
                .Opportunities.IgnoreQueryFilters()
                .Where(o => o.TenantId == scripeId && !o.IsDeleted)
                .ToListAsync();

            foreach (var opp in staleOpps)
            {
                if (opp.Title.StartsWith("Delta Regional", StringComparison.Ordinal))
                {
                    opp.AccountId = legacyFedAccountId;
                    opp.PartyId = DevSeedConstants.GetScripeDemoFederationOrgPartyId(scripeId);
                }
                else if (!opp.Title.StartsWith("Egyptian Padel", StringComparison.Ordinal))
                {
                    opp.AccountId = legacyClubAccountId;
                    opp.PartyId = DevSeedConstants.GetScripeDemoClubOrgPartyId(scripeId);
                }
            }

            var redSeaOppId = DevSeedConstants.CreateDeterministicGuid(
                scripeId,
                "CrmOpportunity",
                4
            );
            var redSeaActivity = await staleCtx
                .SalesActivities.IgnoreQueryFilters()
                .FirstAsync(a => a.TenantId == scripeId && a.OpportunityId == redSeaOppId);
            redSeaActivity.AccountId = legacyClubAccountId;
            redSeaActivity.PartyId = DevSeedConstants.GetScripeDemoClubOrgPartyId(scripeId);

            await staleCtx.SaveChangesAsync();
        }

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = new SqlServerCRMDbContext(options, new DatabaseOptions());
        var healedOpps = await verifyCtx
            .Opportunities.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(o => o.TenantId == scripeId && !o.IsDeleted)
            .ToListAsync();

        healedOpps.Should().HaveCount(6);
        healedOpps.Select(o => o.AccountId!.Value).Distinct().Should().HaveCount(6);
        healedOpps.Select(o => o.PartyId!.Value).Distinct().Should().HaveCount(6);

        var healedRedSeaOpp = healedOpps.Single(o =>
            o.Title.StartsWith("Red Sea Resorts", StringComparison.Ordinal)
        );
        var healedRedSeaActivity = await verifyCtx
            .SalesActivities.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(a => a.TenantId == scripeId && a.OpportunityId == healedRedSeaOpp.Id);
        healedRedSeaActivity.AccountId.Should().Be(healedRedSeaOpp.AccountId);
        healedRedSeaActivity.PartyId.Should().Be(healedRedSeaOpp.PartyId);
    }
}
