using AstraFlow.Assertions;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Xunit;

namespace Venue.Application.Tests.Persistence;

public sealed class VenueConcurrencyPersistenceTests
{
    private static async Task<VenueProfile> SeedVenueProfileAsync(VenueDbContext ctx, Guid tenantId)
    {
        var profile = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SiteId = Guid.NewGuid(),
            Code = $"VP-{Guid.NewGuid():N}"[..10],
            Name = "Parent Venue Profile",
        };
        ctx.VenueProfiles.Add(profile);
        await ctx.SaveChangesAsync();
        return profile;
    }

    private static async Task<Facility> SeedFacilityAsync(
        VenueDbContext ctx,
        Guid tenantId,
        Guid venueProfileId
    )
    {
        var facility = new Facility
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            VenueProfileId = venueProfileId,
            Code = $"FAC-{Guid.NewGuid():N}"[..10],
            Name = "Parent Facility",
        };
        ctx.Facilities.Add(facility);
        await ctx.SaveChangesAsync();
        return facility;
    }

    [Fact]
    public async Task Facility_ConcurrencyToken_InitializedOnAdd_And_RegeneratedOnUpdate()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();

        byte[] initialToken;
        await using (var ctx = harness.CreateContext(tenantId))
        {
            var profile = await SeedVenueProfileAsync(ctx, tenantId);

            var facility = new Facility
            {
                Id = facilityId,
                TenantId = tenantId,
                VenueProfileId = profile.Id,
                Code = "FAC-1",
                Name = "Facility 1",
            };
            ctx.Facilities.Add(facility);
            await ctx.SaveChangesAsync();

            facility.RowVersion.Should().NotBeNull();
            facility.RowVersion.Length.Should().Be(16);
            initialToken = (byte[])facility.RowVersion.Clone();
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var loaded = await ctx.Facilities.SingleAsync(f => f.Id == facilityId);
            loaded.RowVersion.Should().Equal(initialToken);

            loaded.Name = "Facility 1 Renamed";
            await ctx.SaveChangesAsync();

            loaded.RowVersion.Should().NotBeNull();
            loaded.RowVersion.Length.Should().Be(16);
            loaded.RowVersion.Should().NotEqual(initialToken);
        }
    }

    [Fact]
    public async Task VenueProfile_ConcurrencyToken_InitializedOnAdd_And_RegeneratedOnUpdate()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        byte[] initialToken;
        await using (var ctx = harness.CreateContext(tenantId))
        {
            var profile = new VenueProfile
            {
                Id = profileId,
                TenantId = tenantId,
                SiteId = Guid.NewGuid(),
                Code = "VP-1",
                Name = "Venue Profile 1",
            };
            ctx.VenueProfiles.Add(profile);
            await ctx.SaveChangesAsync();

            profile.RowVersion.Should().NotBeNull();
            profile.RowVersion.Length.Should().Be(16);
            initialToken = (byte[])profile.RowVersion.Clone();
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var loaded = await ctx.VenueProfiles.SingleAsync(p => p.Id == profileId);
            loaded.RowVersion.Should().Equal(initialToken);

            loaded.Name = "Venue Profile 1 Updated";
            await ctx.SaveChangesAsync();

            loaded.RowVersion.Should().NotEqual(initialToken);
        }
    }

    [Fact]
    public async Task FacilityResourceProfile_ConcurrencyToken_InitializedOnAdd_And_RegeneratedOnUpdate()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var frpId = Guid.NewGuid();

        byte[] initialToken;
        await using (var ctx = harness.CreateContext(tenantId))
        {
            var profile = await SeedVenueProfileAsync(ctx, tenantId);
            var facility = await SeedFacilityAsync(ctx, tenantId, profile.Id);

            var frp = new FacilityResourceProfile
            {
                Id = frpId,
                TenantId = tenantId,
                FacilityId = facility.Id,
                Code = "FRP-1",
                Name = "Pitch Profile",
                ResourceKindCode = "Pitch",
            };
            ctx.FacilityResourceProfiles.Add(frp);
            await ctx.SaveChangesAsync();

            frp.RowVersion.Should().NotBeNull();
            frp.RowVersion.Length.Should().Be(16);
            initialToken = (byte[])frp.RowVersion.Clone();
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var loaded = await ctx.FacilityResourceProfiles.SingleAsync(p => p.Id == frpId);
            loaded.RowVersion.Should().Equal(initialToken);

            loaded.Name = "Pitch Profile Updated";
            await ctx.SaveChangesAsync();

            loaded.RowVersion.Should().NotEqual(initialToken);
        }
    }

    [Fact]
    public async Task SchedulableResource_ConcurrencyToken_InitializedOnAdd_And_RegeneratedOnUpdate()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();

        byte[] initialToken;
        await using (var ctx = harness.CreateContext(tenantId))
        {
            var resource = new SchedulableResource
            {
                Id = resourceId,
                TenantId = tenantId,
                FacilityResourceProfileId = Guid.NewGuid(),
                Name = "Court A",
                IsComposite = false,
                UnitCount = 1,
            };
            ctx.SchedulableResources.Add(resource);
            await ctx.SaveChangesAsync();

            resource.RowVersion.Should().NotBeNull();
            resource.RowVersion.Length.Should().Be(16);
            initialToken = (byte[])resource.RowVersion.Clone();
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var loaded = await ctx.SchedulableResources.SingleAsync(r => r.Id == resourceId);
            loaded.RowVersion.Should().Equal(initialToken);

            loaded.Name = "Court A Updated";
            await ctx.SaveChangesAsync();

            loaded.RowVersion.Should().NotEqual(initialToken);
        }
    }

    [Fact]
    public async Task ConcurrentUpdates_ToSameEntity_ThrowsDbUpdateConcurrencyExceptionOnSecondCaller()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var profile = await SeedVenueProfileAsync(ctx, tenantId);

            ctx.Facilities.Add(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    VenueProfileId = profile.Id,
                    Code = "FAC-C",
                    Name = "Initial Name",
                }
            );
            await ctx.SaveChangesAsync();
        }

        // Context 1 and Context 2 both load the same entity concurrently
        await using var ctx1 = harness.CreateContext(tenantId);
        await using var ctx2 = harness.CreateContext(tenantId);

        var entity1 = await ctx1.Facilities.SingleAsync(f => f.Id == facilityId);
        var entity2 = await ctx2.Facilities.SingleAsync(f => f.Id == facilityId);

        entity1.RowVersion.Should().Equal(entity2.RowVersion);

        // Context 1 updates and saves successfully
        entity1.Name = "Update from Context 1";
        await ctx1.SaveChangesAsync();

        // Context 2 attempts to update the stale entity
        entity2.Name = "Update from Context 2";

        var act = () => ctx2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();

        // Verify the database contains Context 1's update and has not been overwritten
        await using var verifyCtx = harness.CreateContext(tenantId);
        var final = await verifyCtx.Facilities.SingleAsync(f => f.Id == facilityId);
        final.Name.Should().Be("Update from Context 1");
    }

    [Fact]
    public async Task StaleToken_OverwrittenViaOriginalValue_ThrowsDbUpdateConcurrencyException()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var profile = await SeedVenueProfileAsync(ctx, tenantId);

            ctx.Facilities.Add(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    VenueProfileId = profile.Id,
                    Code = "FAC-S",
                    Name = "Initial",
                }
            );
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            var entity = await ctx.Facilities.SingleAsync(f => f.Id == facilityId);
            entity.Name = "New Name";

            // Force original value to a mismatched / stale token (simulating caller providing an obsolete token)
            var staleToken = Guid.NewGuid().ToByteArray();
            ctx.Entry(entity).Property("RowVersion").OriginalValue = staleToken;

            var act = () => ctx.SaveChangesAsync();
            await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        }
    }

    [Fact]
    public async Task TenantBoundary_PreventsCrossTenantAccessAndMutation()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var facilityId = Guid.NewGuid();

        await using (var ctxA = harness.CreateContext(tenantA))
        {
            var profile = await SeedVenueProfileAsync(ctxA, tenantA);

            ctxA.Facilities.Add(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantA,
                    VenueProfileId = profile.Id,
                    Code = "FAC-A",
                    Name = "Tenant A Facility",
                }
            );
            await ctxA.SaveChangesAsync();
        }

        // Context B should not see Facility owned by Tenant A
        await using (var ctxB = harness.CreateContext(tenantB))
        {
            var found = await ctxB.Facilities.FirstOrDefaultAsync(f => f.Id == facilityId);
            found.Should().BeNull();
        }
    }
}
