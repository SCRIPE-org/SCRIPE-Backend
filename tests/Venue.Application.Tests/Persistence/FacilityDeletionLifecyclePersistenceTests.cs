using AstraFlow.Assertions;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

public sealed class FacilityDeletionLifecyclePersistenceTests
{
    [Fact]
    public async Task Facility_cleanup_blocks_active_resources_then_archives_orphaned_profiles_atomically()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var resourceProfileId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();

        await using (var seed = harness.CreateContext(tenantId))
        {
            seed.VenueProfiles.Add(
                new VenueProfile
                {
                    Id = venueProfileId,
                    TenantId = tenantId,
                    SiteId = Guid.NewGuid(),
                    Code = "VENUE-CLEANUP",
                    Name = "Cleanup Venue",
                }
            );
            seed.Facilities.Add(
                new Facility
                {
                    Id = facilityId,
                    TenantId = tenantId,
                    VenueProfileId = venueProfileId,
                    Code = "FAC-CLEANUP",
                    Name = "Cleanup Facility",
                }
            );
            seed.FacilityResourceProfiles.Add(
                new FacilityResourceProfile
                {
                    Id = resourceProfileId,
                    TenantId = tenantId,
                    FacilityId = facilityId,
                    Code = "COURT-PROFILE",
                    Name = "Court Profile",
                    ResourceKindCode = "COURT",
                }
            );
            seed.SchedulableResources.Add(
                new SchedulableResource
                {
                    Id = resourceId,
                    TenantId = tenantId,
                    FacilityResourceProfileId = resourceProfileId,
                    Name = "Court 1",
                    UnitCount = 1,
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var active = harness.CreateContext(tenantId))
        {
            var repository = new FacilityRepository(active);
            (await repository.HasActiveSchedulableResourcesAsync(facilityId)).Should().BeTrue();
        }

        await using (var archiveCourt = harness.CreateContext(tenantId))
        {
            var court = await archiveCourt.SchedulableResources.SingleAsync(r =>
                r.Id == resourceId
            );
            archiveCourt.SchedulableResources.Remove(court);
            await archiveCourt.SaveChangesAsync();
        }

        await using (var cleanup = harness.CreateContext(tenantId))
        {
            var repository = new FacilityRepository(cleanup);
            (await repository.HasActiveSchedulableResourcesAsync(facilityId)).Should().BeFalse();

            await repository.ArchiveOrphanedResourceProfilesAsync(facilityId);
            var facility = await repository.GetByIdAsync(facilityId);
            facility.Should().NotBeNull();
            repository.Delete(facility!);
            await cleanup.SaveChangesAsync();
        }

        await using var verify = harness.CreateContext(tenantId);
        var facilityRow = await verify
            .Facilities.IgnoreQueryFilters()
            .SingleAsync(f => f.Id == facilityId);
        var profileRow = await verify
            .FacilityResourceProfiles.IgnoreQueryFilters()
            .SingleAsync(p => p.Id == resourceProfileId);
        var resourceRow = await verify
            .SchedulableResources.IgnoreQueryFilters()
            .SingleAsync(r => r.Id == resourceId);

        facilityRow.IsDeleted.Should().BeTrue();
        profileRow.IsDeleted.Should().BeTrue();
        resourceRow.IsDeleted.Should().BeTrue();
    }
}
