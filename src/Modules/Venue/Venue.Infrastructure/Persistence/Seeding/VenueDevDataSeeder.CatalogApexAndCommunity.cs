using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetApexAndCommunityResourceConfigs() =>
        [
            // ── APEX CHAMPIONS CENTER (USA) ──
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = DevSeedConstants.ApexAquaticsFacilityId,
                FacilityCode = "POOL-01",
                FacilityName = "Olympic 50m Competition Pool",
                ResourceCode = "LANE-COMP-1",
                ResourceName = "Olympic Competition Pool Lanes 1-4",
                KindCode = "Swimming",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = DevSeedConstants.ApexAquaticsFacilityId,
                FacilityCode = "POOL-01",
                FacilityName = "Olympic 50m Competition Pool",
                ResourceCode = "LANE-COMP-2",
                ResourceName = "Olympic Competition Pool Lanes 5-8",
                KindCode = "Swimming",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = DevSeedConstants.ApexHydroFacilityId,
                FacilityCode = "HYDRO-01",
                FacilityName = "Hydrotherapy & Warm-up Pavilion",
                ResourceCode = "POOL-WARMUP-25M",
                ResourceName = "25m Warm-up & Recovery Pool",
                KindCode = "Swimming",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1576013551627-0cc20b96c2a7?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = new Guid("bb112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "CROSSFIT-01",
                FacilityName = "Apex Strength & Conditioning Complex",
                ResourceCode = "APEX-CROSSFIT-1",
                ResourceName = "Apex Elite CrossFit Box",
                KindCode = "CrossFit/Gym",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = new Guid("cc112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "TRACK-APEX",
                FacilityName = "Apex Athletics Stadium",
                ResourceCode = "APEX-TRACK-1",
                ResourceName = "400m Championship Tartan Track",
                KindCode = "Running/Athletics",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = new Guid("dd112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COURTS-APEX",
                FacilityName = "Apex Racquet & Ball Pavilion",
                ResourceCode = "APEX-TENNIS-1",
                ResourceName = "Hardcourt Championship Tennis Court 1",
                KindCode = "Tennis",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = new Guid("dd112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COURTS-APEX",
                FacilityName = "Apex Racquet & Ball Pavilion",
                ResourceCode = "APEX-BASKETBALL-1",
                ResourceName = "Fieldhouse Basketball Arena",
                KindCode = "Basketball",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1519861531473-9200262188bf?auto=format&fit=crop&w=1200&q=80",
            },
            // ── ALEXANDRIA COMMUNITY SPORTS ──
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = DevSeedConstants.CommunityHubFacilityId,
                FacilityCode = "COMM-01",
                FacilityName = "Multi-Purpose Grass Turf",
                ResourceCode = "COMM-PITCH",
                ResourceName = "Community Field 1 (Full 11v11 Grass)",
                KindCode = "Football",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = DevSeedConstants.CommunityFiveASideFacilityId,
                FacilityCode = "FIVE-A-SIDE",
                FacilityName = "Stanley 5-a-side Artificial Pitches",
                ResourceCode = "COMM-5A-A",
                ResourceName = "5-a-side Turf Pitch A",
                KindCode = "5-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = DevSeedConstants.CommunityFiveASideFacilityId,
                FacilityCode = "FIVE-A-SIDE",
                FacilityName = "Stanley 5-a-side Artificial Pitches",
                ResourceCode = "COMM-5A-B",
                ResourceName = "5-a-side Turf Pitch B",
                KindCode = "5-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = new Guid("ee112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COMM-OUTDOOR",
                FacilityName = "Stanley Coastal Outdoor Courts",
                ResourceCode = "COMM-HOOPS-1",
                ResourceName = "Stanley Community Outdoor Basketball Court",
                KindCode = "Basketball",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1546519638-68e109498ffc?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = new Guid("ee112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COMM-OUTDOOR",
                FacilityName = "Stanley Coastal Outdoor Courts",
                ResourceCode = "COMM-VOLLEYBALL-1",
                ResourceName = "Alexandria Coastal Sand Volleyball Court",
                KindCode = "Volleyball",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = new Guid("ee112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COMM-OUTDOOR",
                FacilityName = "Stanley Coastal Outdoor Courts",
                ResourceCode = "COMM-PADEL-1",
                ResourceName = "Alexandria Youth Community Padel Court",
                KindCode = "Padel",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = new Guid("ee112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COMM-OUTDOOR",
                FacilityName = "Stanley Coastal Outdoor Courts",
                ResourceCode = "COMM-TRACK-1",
                ResourceName = "Community Youth 200m Running Track",
                KindCode = "Running/Athletics",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
        ];
}
