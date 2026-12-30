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
        Guid scripeUserId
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

        var userEmailResolver = Substitute.For<ITenantUserEmailResolver>();
        userEmailResolver
            .ResolveAsync(scripeId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantUserContact(
                    InternalTenantConstants.DefaultScripeTenantUserEmail,
                    "SCRIPE User",
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    scripeUserId
                )
            );

        services.AddSingleton(tenantResolver);
        services.AddSingleton(userEmailResolver);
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
        var scripeUserId = Guid.NewGuid();
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(scripeId);

        var dbName = $"ScripeCrmDevSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        RegisterScripeResolvers(services, scripeId, scripeUserId);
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
                .AccountContactRefs.IgnoreQueryFilters()
                .Where(a => a.TenantId == scripeId && !a.IsDeleted)
                .ToListAsync();
            var contacts = await firstVerify
                .PersonContactRefs.IgnoreQueryFilters()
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
            accounts.Select(a => a.CanonicalContactId).Distinct().Should().HaveCountGreaterThanOrEqualTo(6);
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
            opps.Should().OnlyContain(o => o.AccountId.HasValue && o.CanonicalContactId.HasValue);
            opps.Select(o => o.AccountId!.Value).Distinct().Should().HaveCount(opps.Count);
            opps.Select(o => o.CanonicalContactId!.Value).Distinct().Should().HaveCount(opps.Count);
            var accountsById = accounts.ToDictionary(a => a.Id);
            foreach (var opp in opps)
            {
                accountsById.Should().ContainKey(opp.AccountId!.Value);
                accountsById[opp.AccountId!.Value].CanonicalContactId.Should().Be(opp.CanonicalContactId!.Value);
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
            redSeaActivity.CanonicalContactId.Should().Be(redSeaOpp.CanonicalContactId);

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
        (await secondVerify.AccountContactRefs.IgnoreQueryFilters().CountAsync(a => a.TenantId == id))
            .Should()
            .Be(firstAccounts);
        (await secondVerify.PersonContactRefs.IgnoreQueryFilters().CountAsync(c => c.TenantId == id))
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
        var scripeUserId = Guid.NewGuid();
        var dbName = $"ScripeCrmHeal_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        RegisterScripeResolvers(services, scripeId, scripeUserId);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMDevDataSeeder();

        await seeder.SeedDevAsync(sp);

        var legacyClubAccountId = DevSeedConstants.CreateDeterministicGuid(
            scripeId,
            "CrmAccountContactRef",
            1
        );
        var legacyFedAccountId = DevSeedConstants.CreateDeterministicGuid(
            scripeId,
            "CrmAccountContactRef",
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
                    opp.CanonicalContactId = DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeId);
                }
                else if (!opp.Title.StartsWith("Egyptian Padel", StringComparison.Ordinal))
                {
                    opp.AccountId = legacyClubAccountId;
                    opp.CanonicalContactId = DevSeedConstants.GetScripeDemoClubOrgContactId(scripeId);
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
            redSeaActivity.CanonicalContactId = DevSeedConstants.GetScripeDemoClubOrgContactId(scripeId);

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
        healedOpps.Select(o => o.CanonicalContactId!.Value).Distinct().Should().HaveCount(6);

        var healedRedSeaOpp = healedOpps.Single(o =>
            o.Title.StartsWith("Red Sea Resorts", StringComparison.Ordinal)
        );
        var healedRedSeaActivity = await verifyCtx
            .SalesActivities.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(a => a.TenantId == scripeId && a.OpportunityId == healedRedSeaOpp.Id);
        healedRedSeaActivity.AccountId.Should().Be(healedRedSeaOpp.AccountId);
        healedRedSeaActivity.CanonicalContactId.Should().Be(healedRedSeaOpp.CanonicalContactId);

        var settings = await verifyCtx
            .TenantSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(s => s.TenantId == scripeId && !s.IsDeleted);
        using var doc = System.Text.Json.JsonDocument.Parse(settings.CustomFieldsConfigJson!);
        var crmRoles = doc
            .RootElement.GetProperty("crmRoles")
            .EnumerateArray()
            .ToDictionary(
                r => r.GetProperty("key").GetString()!,
                r =>
                    r.GetProperty("memberNames")
                        .EnumerateArray()
                        .Select(n => n.GetString()!)
                        .ToList(),
                StringComparer.OrdinalIgnoreCase
            );

        crmRoles["pipe_role:deal_desk"].Should().Contain(["Nourhan Zaki", "Farida Hassan"]);
        crmRoles["pipe_role:commercial_director"].Should().Contain("Karim El-Naggar");
        crmRoles["pipe_role:sponsorship_board"].Should().Contain("Hossam El-Shafei");
        crmRoles["pipe_role:finance_gatekeeper"].Should().Contain("Rania El-Masry");
        crmRoles["pipe_role:legal_reviewer"].Should().Contain("Yasmine Mansour");
        crmRoles["pipe_role:venue_ops_lead"].Should().Contain("Mostafa Hamed");
    }

    [Fact]
    public async Task SeedDevAsync_UpgradesLegacyTwoRoleGovernanceJsonIdempotently_WhilePreservingCustomOverrides()
    {
        var scripeId = Guid.NewGuid();
        var scripeUserId = Guid.NewGuid();
        var dbName = $"ScripeCrmGovUpgrade_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        RegisterScripeResolvers(services, scripeId, scripeUserId);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));
        await using var sp = services.BuildServiceProvider();

        var seeder = new CRMDevDataSeeder();
        await seeder.SeedDevAsync(sp);

        // Simulate legacy 2-role seeded JSON -> should upgrade to all SCRIPE workflow roles on re-seed.
        await using (var staleCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            var settings = await staleCtx
                .TenantSettings.IgnoreQueryFilters()
                .FirstAsync(s => s.TenantId == scripeId && !s.IsDeleted);
            settings.CustomFieldsConfigJson =
                "{\"customFields\":[{\"id\":\"cf-scripe-opp-rollout-sites\",\"entityTypeKey\":\"crm.opportunity\",\"key\":\"deployment_site_count\",\"labelEn\":\"Target Deployment Sites\",\"labelAr\":\"عدد الفروع المستهدفة\",\"valueType\":\"Number\",\"isRequired\":false,\"defaultStageGateKey\":\"default.proposal\",\"createdAtIso\":\"2026-01-01T00:00:00.000Z\"},{\"id\":\"cf-scripe-opp-msa-ref\",\"entityTypeKey\":\"crm.opportunity\",\"key\":\"msa_contract_reference\",\"labelEn\":\"MSA / Legal Reference ID\",\"labelAr\":\"رقم مرجع الاتفاقية القانونية\",\"valueType\":\"Text\",\"isRequired\":false,\"defaultStageGateKey\":\"default.negotiation\",\"createdAtIso\":\"2026-01-01T00:00:00.000Z\"}],\"crmRoles\":[{\"id\":\"pipe-role-deal-desk\",\"key\":\"pipe_role:deal_desk\",\"nameEn\":\"SCRIPE Deal Desk Approver\",\"nameAr\":\"معتمد مكتب صفقات سكرايب\",\"descriptionEn\":\"Reviews EGP pricing tiers, multi-branch discounts, and SLA commitments.\",\"descriptionAr\":\"يراجع خطط التسعير بالجنيه المصري وخصومات الفروع المتعددة ومستويات الخدمة.\",\"memberNames\":[\"Nourhan Zaki\",\"Karim El-Naggar\"],\"maxApprovalThresholdAmount\":500000,\"backupRoleKey\":\"pipe_role:commercial_director\",\"color\":\"blue\",\"permissions\":[\"crm.opportunities.read\",\"crm.opportunities.stage\",\"crm.opportunities.stage.override\"],\"isSystem\":true},{\"id\":\"pipe-role-commercial-director\",\"key\":\"pipe_role:commercial_director\",\"nameEn\":\"SCRIPE Commercial Director Sign-Off\",\"nameAr\":\"اعتماد المدير التجاري - سكرايب\",\"descriptionEn\":\"Executive commercial sign-off for enterprise club rollouts and federation deals.\",\"descriptionAr\":\"الاعتماد التجاري التنفيذي لعقود الأندية الكبرى والاتحادات الرياضية.\",\"memberNames\":[\"Karim El-Naggar\",\"SCRIPE User\"],\"maxApprovalThresholdAmount\":2000000,\"backupRoleKey\":null,\"color\":\"indigo\",\"permissions\":[\"crm.opportunities.read\",\"crm.opportunities.stage\",\"crm.opportunities.stage.override\",\"crm.opportunities.close\",\"crm.workflow_roles.manage\"],\"isSystem\":true}],\"buyingCommitteeRoles\":[{\"key\":\"DecisionMaker\",\"labelEn\":\"Club / Federation Decision Maker\",\"labelAr\":\"صانع القرار\",\"isSystem\":true},{\"key\":\"ExecutiveSponsor\",\"labelEn\":\"Board / Executive Sponsor\",\"labelAr\":\"الراعي التنفيذي\",\"isSystem\":true},{\"key\":\"TechnicalEvaluator\",\"labelEn\":\"IT & Ops Evaluator\",\"labelAr\":\"المقيّم التقني والتشغيلي\",\"isSystem\":true}],\"configuredLossReasons\":[{\"code\":\"TIMING_DEFERRED\",\"labelEn\":\"Timing / Budget Cycle Deferred\",\"labelAr\":\"تأجيل التوقيت أو دورة الميزانية\"},{\"code\":\"SCOPE_MISMATCH\",\"labelEn\":\"Scope / Facility Fit Mismatch\",\"labelAr\":\"عدم ملاءمة النطاق\"},{\"code\":\"COMPETITOR\",\"labelEn\":\"Lost to Competing System\",\"labelAr\":\"خسارة لصالح نظام منافس\"},{\"code\":\"PRICING\",\"labelEn\":\"Commercial Terms / Pricing\",\"labelAr\":\"التسعير أو الشروط التجارية\"}],\"configuredActivityTypes\":[{\"code\":\"Note\",\"labelEn\":\"Note\",\"labelAr\":\"ملاحظة\"},{\"code\":\"CallLog\",\"labelEn\":\"Call Log\",\"labelAr\":\"سجل مكالمة\"},{\"code\":\"MeetingLog\",\"labelEn\":\"Demo / Meeting Log\",\"labelAr\":\"سجل عرض أو اجتماع\"}]}";
            settings.AdvanceRowVersion();
            await staleCtx.SaveChangesAsync();
        }

        await seeder.SeedDevAsync(sp);

        await using (var upgradedCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            var settings = await upgradedCtx
                .TenantSettings.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(s => s.TenantId == scripeId && !s.IsDeleted);
            settings.CustomFieldsConfigJson.Should().Contain("pipe_role:sponsorship_board");
            settings.CustomFieldsConfigJson.Should().Contain("Rania El-Masry");
        }
    }
}
