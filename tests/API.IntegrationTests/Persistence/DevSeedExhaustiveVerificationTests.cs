using System.Net.Http;
using AstraFlow.Assertions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence;
using Xunit;

namespace API.IntegrationTests.Persistence;

public class DevSeedExhaustiveVerificationTests
{
    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("SCRIPE_Database__ConnectionString")
        ?? Environment.GetEnvironmentVariable("Database__ConnectionString")
        ?? "Host=localhost;Port=5432;Database=SCRIPE_SHARED;Username=postgres;Password=postgres;";

    private IdentityDbContext CreateIdentityContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>();
        optionsBuilder.UseNpgsql(ConnectionString);
        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "identity",
        };
        return new PostgreSqlIdentityDbContext(optionsBuilder.Options, dbOptions);
    }

    private PartyKernelDbContext CreatePartyKernelContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlPartyKernelDbContext>();
        optionsBuilder.UseNpgsql(ConnectionString);
        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "party",
        };
        return new PostgreSqlPartyKernelDbContext(optionsBuilder.Options, dbOptions);
    }

    private VenueDbContext CreateVenueContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>();
        optionsBuilder.UseNpgsql(ConnectionString);
        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "venue",
        };
        return new PostgreSqlVenueDbContext(optionsBuilder.Options, dbOptions);
    }

    private OrganizationCoreDbContext CreateOrganizationCoreContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>();
        optionsBuilder.UseNpgsql(ConnectionString);
        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "organizationcore",
        };
        return new PostgreSqlOrganizationCoreDbContext(optionsBuilder.Options, dbOptions);
    }

    private CRMDbContext CreateCrmContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>();
        optionsBuilder.UseNpgsql(ConnectionString);
        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "crm",
        };
        return new PostgreSqlCRMDbContext(optionsBuilder.Options, dbOptions);
    }

    [Fact]
    public async Task Verify_Identity_Seed_Invariants()
    {
        await using var identityCtx = CreateIdentityContext();
        if (!await identityCtx.Database.CanConnectAsync())
            return;

        // 1. Platform Admins Invariant: Only ONE protected platform admin (superadmin)
        var platformAdmins = await identityCtx
            .Admins.IgnoreQueryFilters()
            .Where(a => a.TenantId == null)
            .ToListAsync();

        platformAdmins.Should().NotBeEmpty();
        var protectedPlatformAdmins = platformAdmins.Where(a => a.IsProtected).ToList();
        protectedPlatformAdmins.Should().ContainSingle();
        protectedPlatformAdmins[0].Username.Should().Be("superadmin");

        // Non-protected platform staff
        var nonProtectedPlatform = platformAdmins.Where(a => !a.IsProtected).ToList();
        nonProtectedPlatform
            .Select(a => a.Username)
            .Should()
            .Contain(["opsadmin", "auditor", "platformsupport"]);

        // Verify password hash for superadmin
        BCrypt
            .Net.BCrypt.Verify("P@ssw0rd", protectedPlatformAdmins[0].PasswordHash)
            .Should()
            .BeTrue();

        // 2. Tenants: All 5 tenants must exist
        var tenants = await identityCtx.Tenants.IgnoreQueryFilters().ToListAsync();
        tenants.Select(t => t.Id).Should().Contain(DevSeedConstants.AllTenantIds.ToArray());

        // 3. For EACH of the 5 tenants: Only ONE protected tenant admin
        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            var tenantAdmins = await identityCtx
                .Admins.IgnoreQueryFilters()
                .Where(a => a.TenantId == tenantId)
                .ToListAsync();

            tenantAdmins.Should().NotBeEmpty();
            var protectedTenantAdmins = tenantAdmins.Where(a => a.IsProtected).ToList();
            protectedTenantAdmins.Should().ContainSingle();
            protectedTenantAdmins[0].Username.Should().EndWith("admin");

            // Verify password
            BCrypt
                .Net.BCrypt.Verify("P@ssw0rd", protectedTenantAdmins[0].PasswordHash)
                .Should()
                .BeTrue();

            // All other staff must have IsProtected = false
            var otherStaff = tenantAdmins.Where(a => !a.IsProtected).ToList();
            otherStaff.Should().NotBeEmpty();
            otherStaff.Count.Should().BeGreaterThanOrEqualTo(6);

            // Verify universal password on staff accounts
            foreach (var staff in otherStaff.Take(3))
            {
                BCrypt.Net.BCrypt.Verify("P@ssw0rd", staff.PasswordHash).Should().BeTrue();
            }
        }

        // 4. Portal Users: 300 users per tenant
        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            var userCount = await identityCtx
                .Users.IgnoreQueryFilters()
                .CountAsync(u => u.TenantId == tenantId);
            userCount.Should().BeGreaterThanOrEqualTo(300);
        }
    }

    [Fact]
    public async Task Verify_PartyKernel_Seed_Data()
    {
        await using var partyCtx = CreatePartyKernelContext();
        if (!await partyCtx.Database.CanConnectAsync())
            return;

        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            // 1. Persons: at least 300 per tenant
            var personCount = await partyCtx
                .PartyPeople.IgnoreQueryFilters()
                .CountAsync(p => p.TenantId == tenantId);
            personCount.Should().BeGreaterThanOrEqualTo(300);

            // 2. Organizations: at least 50 per tenant
            var orgCount = await partyCtx
                .PartyOrganizations.IgnoreQueryFilters()
                .CountAsync(o => o.TenantId == tenantId);
            orgCount.Should().BeGreaterThanOrEqualTo(50);

            // 3. Guardian Relationships: at least 80 per tenant
            var guardianCount = await partyCtx
                .PartyRelationships.IgnoreQueryFilters()
                .CountAsync(r =>
                    r.TenantId == tenantId
                    && r.RelationshipType
                        == global::PartyKernel.Domain.Enums.PartyRelationshipType.Guardian
                );
            guardianCount.Should().BeGreaterThanOrEqualTo(80);

            // 4. Contact points: phone and email contact points
            var contactPointCount = await partyCtx
                .ContactPoints.IgnoreQueryFilters()
                .CountAsync(c => c.TenantId == tenantId);
            contactPointCount.Should().BeGreaterThan(500);

            // 5. Party Roles
            var roleCount = await partyCtx
                .PartyRoles.IgnoreQueryFilters()
                .CountAsync(r => r.TenantId == tenantId);
            roleCount.Should().BeGreaterThan(300);
        }
    }

    [Fact]
    public async Task Verify_Venue_Seed_Data_And_CrossModule_Linkage()
    {
        await using var venueCtx = CreateVenueContext();
        await using var partyCtx = CreatePartyKernelContext();
        if (!await venueCtx.Database.CanConnectAsync())
            return;

        // 1. Schedulable Resources across categories
        var resources = await venueCtx.SchedulableResources.IgnoreQueryFilters().ToListAsync();
        resources.Should().NotBeEmpty();
        resources.Count.Should().BeGreaterThan(20);

        var kinds = await venueCtx
            .FacilityResourceProfiles.IgnoreQueryFilters()
            .Select(p => p.ResourceKindCode)
            .Distinct()
            .ToListAsync();
        kinds
            .Should()
            .Contain([
                "Football",
                "Padel",
                "Tennis",
                "Swimming",
                "Squash",
                "Basketball",
                "Volleyball",
                "5-a-side",
            ]);

        // 2. Realistic pitch image URLs
        var profiles = await venueCtx.FacilityResourceProfiles.IgnoreQueryFilters().ToListAsync();
        profiles.Should().NotBeEmpty();
        foreach (var prof in profiles)
        {
            prof.Description.Should().NotBeNullOrWhiteSpace();
            prof.Description.Should().Contain("https://images.unsplash.com/");
        }

        // 3. Reservations: over 1,000 reservations
        var reservations = await venueCtx.Reservations.IgnoreQueryFilters().ToListAsync();
        reservations.Count.Should().BeGreaterThan(1000);

        // 4. Reservation Lifecycles: past, present, future across lifecycle states
        var statuses = reservations.Select(r => r.Status).Distinct().ToList();
        statuses
            .Should()
            .Contain([
                ReservationStatus.Requested,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                ReservationStatus.CheckedIn,
                ReservationStatus.Completed,
                ReservationStatus.Cancelled,
                ReservationStatus.Rejected,
            ]);

        // 5. Crucial Cross-Module Connection: Reservations refer to REAL Party records in PartyKernel
        var allPartyIds = (
            await partyCtx.Parties.IgnoreQueryFilters().Select(p => p.Id).ToListAsync()
        ).ToHashSet();

        allPartyIds.Should().NotBeEmpty();

        foreach (var res in reservations)
        {
            allPartyIds
                .Should()
                .Contain(
                    res.CustomerPartyId,
                    $"Reservation {res.ReservationNumber} CustomerPartyId must link to an existing Party record"
                );
            allPartyIds
                .Should()
                .Contain(
                    res.BookerPartyId,
                    $"Reservation {res.ReservationNumber} BookerPartyId must link to an existing Party record"
                );
            allPartyIds
                .Should()
                .Contain(
                    res.PayerPartyId,
                    $"Reservation {res.ReservationNumber} PayerPartyId must link to an existing Party record"
                );
        }

        // 6. Active Booking Holds with countdown
        var activeHolds = await venueCtx
            .BookingHolds.IgnoreQueryFilters()
            .Where(h => h.Status == BookingHoldStatus.Active)
            .ToListAsync();
        activeHolds.Should().NotBeEmpty();

        // 7. Maintenance Blocks and Blackouts exist
        var maintenanceBlocks = await venueCtx.MaintenanceBlocks.IgnoreQueryFilters().ToListAsync();
        maintenanceBlocks.Should().NotBeEmpty();

        var blackouts = await venueCtx.Blackouts.IgnoreQueryFilters().ToListAsync();
        blackouts.Should().NotBeEmpty();
    }

    /// <summary>
    /// Verifies SCRIPE internal tenant development dogfooding across Identity, OrganizationCore,
    /// PartyKernel, Venue Demo Arena, and EGP-denominated CRM records while keeping the six
    /// commercial clubs in <see cref="DevSeedConstants.AllTenantIds"/> untouched.
    /// </summary>
    /// <returns>A task representing the asynchronous exhaustive dogfooding verification.</returns>
    [Fact]
    public async Task Verify_Scripe_Internal_Dev_Dogfooding()
    {
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(InternalTenantConstants.ScripeTenantId);

        await using var identityCtx = CreateIdentityContext();
        if (!await identityCtx.Database.CanConnectAsync())
            return;

        await using var orgCtx = CreateOrganizationCoreContext();
        await using var partyCtx = CreatePartyKernelContext();
        await using var venueCtx = CreateVenueContext();
        await using var crmCtx = CreateCrmContext();

        var scripeId = InternalTenantConstants.ScripeTenantId;

        var scripeTenant = await identityCtx
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == scripeId);
        scripeTenant.Should().NotBeNull();
        scripeTenant!.Kind.Should().Be(TenantKind.Internal);
        scripeTenant.Code.Should().Be(InternalTenantConstants.ScripeTenantCode);

        var scripeAdmin = await identityCtx
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a =>
                a.TenantId == scripeId
                && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
            );
        scripeAdmin.Should().NotBeNull();
        scripeAdmin!.MustChangePassword.Should().BeFalse();
        scripeAdmin.IsProtected.Should().BeTrue();
        BCrypt
            .Net.BCrypt.Verify(DevSeedConstants.DefaultPassword, scripeAdmin.PasswordHash)
            .Should()
            .BeTrue();

        var scripeSite = await orgCtx
            .Sites.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == DevSeedConstants.ScripeDemoSiteId);
        scripeSite.Should().NotBeNull();
        scripeSite!.TenantId.Should().Be(scripeId);

        var scripeParties = await partyCtx
            .Parties.IgnoreQueryFilters()
            .Where(p => p.TenantId == scripeId && !p.IsDeleted)
            .Select(p => p.Id)
            .ToListAsync();
        scripeParties
            .Should()
            .Contain([
                DevSeedConstants.ScripeDemoClubOrgPartyId,
                DevSeedConstants.ScripeDemoFederationOrgPartyId,
                DevSeedConstants.ScripeDemoDirectorPartyId,
                DevSeedConstants.ScripeDemoOpsLeadPartyId,
                DevSeedConstants.ScripeDemoCoachPartyId,
            ]);

        var scripeFacility = await venueCtx
            .Facilities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(f =>
                f.TenantId == scripeId && f.Id == DevSeedConstants.ScripeDemoArenaFacilityId
            );
        scripeFacility.Should().NotBeNull();

        var scripeReservations = await venueCtx
            .Reservations.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeId && !r.IsDeleted)
            .ToListAsync();
        scripeReservations.Should().HaveCountGreaterThanOrEqualTo(7);
        scripeReservations
            .Should()
            .OnlyContain(r =>
                scripeParties.Contains(r.CustomerPartyId)
                && scripeParties.Contains(r.BookerPartyId)
                && scripeParties.Contains(r.PayerPartyId)
            );

        var scripeCrmSettings = await crmCtx
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == scripeId && !s.IsDeleted);
        scripeCrmSettings.Should().NotBeNull();
        scripeCrmSettings!.BaseCurrencyCode.Should().Be(InternalTenantConstants.ScripeCurrencyCode);
        scripeCrmSettings
            .DefaultDealCurrencyCode.Should()
            .Be(InternalTenantConstants.ScripeCurrencyCode);

        var scripeLeads = await crmCtx
            .Leads.IgnoreQueryFilters()
            .Where(l => l.TenantId == scripeId && !l.IsDeleted)
            .ToListAsync();
        scripeLeads.Should().HaveCountGreaterThanOrEqualTo(5);
        scripeLeads.Should().OnlyContain(l => l.Currency == "EGP");

        var scripeOpps = await crmCtx
            .Opportunities.IgnoreQueryFilters()
            .Where(o => o.TenantId == scripeId && !o.IsDeleted)
            .ToListAsync();
        scripeOpps.Should().HaveCountGreaterThanOrEqualTo(5);
        scripeOpps.Should().OnlyContain(o => o.CurrencyCode == "EGP");
        scripeOpps
            .Select(o => o.Status)
            .Should()
            .Contain([OpportunityStatus.Open, OpportunityStatus.Won, OpportunityStatus.Lost]);
    }
}
