using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CRM.Application.Tests.Seeding;

/// <summary>
/// Verifies idempotent development CRM dogfooding seeding for the SCRIPE internal tenant
/// in <c>EGP</c> without altering the commercial six-club invariants in <see cref="DevSeedConstants.AllTenantIds"/>.
/// </summary>
public sealed class ScripeInternalCrmDevDataSeederTests
{
    /// <summary>
    /// Ensures running <see cref="CRMDevDataSeeder.SeedDevAsync"/> twice populates SCRIPE internal
    /// CRM pipelines, EGP settings, accounts, contacts, leads, deals, stage history, and activities
    /// with zero duplicates and leaves <see cref="DevSeedConstants.AllTenantIds"/> untouched.
    /// </summary>
    /// <returns>A task representing the asynchronous CRM development seeding verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeEgpDogfoodingRecordsIdempotently_OutsideAllTenantIds()
    {
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(InternalTenantConstants.ScripeTenantId);

        var dbName = $"ScripeCrmDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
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
            var scripeId = InternalTenantConstants.ScripeTenantId;

            var settings = await firstVerify
                .TenantSettings.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TenantId == scripeId && !s.IsDeleted);
            settings.Should().NotBeNull();
            settings!.BaseCurrencyCode.Should().Be(InternalTenantConstants.ScripeCurrencyCode);
            settings.DefaultDealCurrencyCode.Should().Be(InternalTenantConstants.ScripeCurrencyCode);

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

            accounts.Should().NotBeEmpty();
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

            opps.Should().HaveCountGreaterThanOrEqualTo(5);
            opps.Should().OnlyContain(o => o.CurrencyCode == "EGP");
            opps
                .Select(o => o.Status)
                .Should()
                .Contain([OpportunityStatus.Open, OpportunityStatus.Won, OpportunityStatus.Lost]);
            history.Should().NotBeEmpty();
            activities.Should().NotBeEmpty();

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
        var id = InternalTenantConstants.ScripeTenantId;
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
}
