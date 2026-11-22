using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task<Dictionary<string, SchedulableResource>> SeedResourceHierarchyAsync(
        VenueDbContext context,
        Guid? scripeTenantId,
        CancellationToken ct
    )
    {
        List<SeedResourceConfig> configs =
        [
            .. GetAhlyResourceConfigs(),
            .. GetCityAndFalconResourceConfigs(),
            .. GetApexAndCommunityResourceConfigs(),
            .. GetArabContractorsResourceConfigs(),
            .. GetExpandedSportsResourceConfigs(),
        ];
        if (scripeTenantId.HasValue)
        {
            configs.AddRange(GetScripeDemoResourceConfigs(scripeTenantId.Value));
        }

        var resourceMap = new Dictionary<string, SchedulableResource>();

        foreach (var rc in configs)
        {
            // 1. Venue Profile
            var venue = await context
                .VenueProfiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    v =>
                        v.TenantId == rc.TenantId
                        && (v.SiteId == rc.SiteId || v.Code == rc.VenueCode),
                    ct
                );
            if (venue == null)
            {
                venue = new VenueProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = rc.TenantId,
                    SiteId = rc.SiteId,
                    Code = rc.VenueCode,
                    Name = rc.VenueName,
                    Description = $"Operational venue campus for site {rc.SiteId}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.VenueProfiles.AddAsync(venue, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Physical Facility
            var facility = await context
                .Facilities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    f =>
                        f.Id == rc.FacilityId
                        || (f.VenueProfileId == venue.Id && f.Code == rc.FacilityCode),
                    ct
                );
            if (facility == null)
            {
                facility = new Facility
                {
                    Id = rc.FacilityId,
                    TenantId = rc.TenantId,
                    VenueProfileId = venue.Id,
                    Code = rc.FacilityCode,
                    Name = rc.FacilityName,
                    Description = $"Physical facility {rc.FacilityName} under venue {rc.VenueCode}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Facilities.AddAsync(facility, ct);
                await context.SaveChangesAsync(ct);
            }

            // 3. Facility Resource Profile
            var resProfile = await context
                .FacilityResourceProfiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    p => p.FacilityId == facility.Id && p.Code == rc.ResourceCode,
                    ct
                );
            if (resProfile == null)
            {
                resProfile = new FacilityResourceProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = rc.TenantId,
                    FacilityId = facility.Id,
                    Code = rc.ResourceCode,
                    Name = rc.ResourceName,
                    ResourceKindCode = rc.KindCode,
                    Description =
                        $"{rc.ResourceName} facility resource profile under {facility.Name}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.FacilityResourceProfiles.AddAsync(resProfile, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                resProfile.ResourceKindCode = rc.KindCode;
                resProfile.Description =
                    $"{rc.ResourceName} facility resource profile under {facility.Name}";
                await context.SaveChangesAsync(ct);
            }

            // 4. Schedulable Resource
            var schedResource = await context
                .SchedulableResources.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.FacilityResourceProfileId == resProfile.Id, ct);
            if (schedResource == null)
            {
                schedResource = new SchedulableResource
                {
                    Id = rc.ResourceId ?? Guid.NewGuid(),
                    TenantId = rc.TenantId,
                    FacilityResourceProfileId = resProfile.Id,
                    Name = rc.ResourceName,
                    Description =
                        $"{rc.ResourceName} operational facility for training, matches, and member bookings.",
                    ImageUrl = rc.ImageUrl,
                    UnitCount = 1,
                    PublicationStatus = PublicationStatus.Published,
                    PublishedAtUtc = DateTime.UtcNow.AddMonths(-6),
                    Capacity = new CapacityPolicy
                    {
                        AllocationMode = ResourceAllocationMode.SingleUnit,
                        MaxConcurrentUsage = 1,
                        OverbookingAllowed = false,
                    },
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.SchedulableResources.AddAsync(schedResource, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                schedResource.Name = rc.ResourceName;
                schedResource.Description =
                    $"{rc.ResourceName} operational facility for training, matches, and member bookings.";
                schedResource.ImageUrl = rc.ImageUrl;
                await context.SaveChangesAsync(ct);
            }

            // 5. Availability Calendar & Weekly Windows
            var cal = await context
                .AvailabilityCalendars.IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.ResourceId == schedResource.Id, ct);
            if (cal == null)
            {
                cal = new AvailabilityCalendar
                {
                    Id = Guid.NewGuid(),
                    TenantId = rc.TenantId,
                    ResourceId = schedResource.Id,
                    TimeZoneId = rc.TimeZone,
                    EffectiveFrom = DateTime.UtcNow.AddYears(-1),
                    EffectiveTo = null,
                    Status = AvailabilityCalendarStatus.Active,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.AvailabilityCalendars.AddAsync(cal, ct);
                await context.SaveChangesAsync(ct);

                var days = new[]
                {
                    DayOfWeek.Monday,
                    DayOfWeek.Tuesday,
                    DayOfWeek.Wednesday,
                    DayOfWeek.Thursday,
                    DayOfWeek.Friday,
                    DayOfWeek.Saturday,
                    DayOfWeek.Sunday,
                };

                foreach (var day in days)
                {
                    var win = new AvailabilityWindow
                    {
                        Id = Guid.NewGuid(),
                        TenantId = rc.TenantId,
                        ResourceId = schedResource.Id,
                        AvailabilityCalendarId = cal.Id,
                        DayOfWeek = day,
                        StartLocal = new TimeOnly(7, 0),
                        EndLocal = new TimeOnly(23, 0),
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    };
                    await context.AvailabilityWindows.AddAsync(win, ct);
                }
                await context.SaveChangesAsync(ct);
            }

            resourceMap[rc.ResourceCode] = schedResource;
        }

        return resourceMap;
    }
}
