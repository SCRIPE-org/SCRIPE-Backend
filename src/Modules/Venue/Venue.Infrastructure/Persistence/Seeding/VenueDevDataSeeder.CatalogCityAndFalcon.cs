using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetCityAndFalconResourceConfigs() =>
        [
            // ── MANCHESTER CITY FC GROUNDS ──
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = DevSeedConstants.CityPitchFacilityId,
                FacilityCode = "PITCH-A",
                FacilityName = "Elite Performance Pitch A",
                ResourceCode = "CITY-P1",
                ResourceName = "City Match Pitch 1 (Hybrid Natural Turf)",
                KindCode = "Football",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = DevSeedConstants.CityPitchFacilityId,
                FacilityCode = "PITCH-A",
                FacilityName = "Elite Performance Pitch A",
                ResourceCode = "CITY-P2",
                ResourceName = "City Reserve Match Pitch 2",
                KindCode = "Football",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = DevSeedConstants.CityIndoorDomeFacilityId,
                FacilityCode = "DOME-01",
                FacilityName = "Indoor Academy Training Dome",
                ResourceCode = "CITY-INDOOR-4G",
                ResourceName = "Indoor 4G Synthetic Match Turf",
                KindCode = "Football",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = DevSeedConstants.CityIndoorDomeFacilityId,
                FacilityCode = "DOME-01",
                FacilityName = "Indoor Academy Training Dome",
                ResourceCode = "CITY-5A-1",
                ResourceName = "Etihad 5-a-side Pro Cage 1",
                KindCode = "5-a-side",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = new Guid("66112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "PERF-LAB",
                FacilityName = "First Team Biomechanics & Performance Lab",
                ResourceCode = "CITY-TRACK-1",
                ResourceName = "City Speed & Biomechanics Sprint Straight",
                KindCode = "Running/Athletics",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = new Guid("66112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "PERF-LAB",
                FacilityName = "First Team Biomechanics & Performance Lab",
                ResourceCode = "CITY-GYM-1",
                ResourceName = "First Team High-Performance Strength Suite",
                KindCode = "CrossFit/Gym",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = new Guid("77112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "PADEL-CITY",
                FacilityName = "Etihad Academy Racquet Center",
                ResourceCode = "CITY-PADEL-1",
                ResourceName = "Etihad Academy Panoramic Padel Court",
                KindCode = "Padel",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            // ── DESERT FALCONS CLUB (Dubai) ──
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconRacquetFacilityId,
                FacilityCode = "PADEL-HUB",
                FacilityName = "Panoramic Padel Courts Pavilion",
                ResourceCode = "COURT-PADEL-1",
                ResourceName = "Padel Panoramic Center Court 1 (Gold Series)",
                KindCode = "Padel",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconRacquetFacilityId,
                FacilityCode = "PADEL-HUB",
                FacilityName = "Panoramic Padel Courts Pavilion",
                ResourceCode = "COURT-PADEL-2",
                ResourceName = "Padel Panoramic Court 2 (Silver Series)",
                KindCode = "Padel",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1599474924187-334a4ae5bd3c?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconRacquetFacilityId,
                FacilityCode = "PADEL-HUB",
                FacilityName = "Panoramic Padel Courts Pavilion",
                ResourceCode = "COURT-PADEL-3",
                ResourceName = "Padel Club Court 3",
                KindCode = "Padel",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconTennisFacilityId,
                FacilityCode = "TENNIS-01",
                FacilityName = "Championship Tennis Center",
                ResourceCode = "TENNIS-CLAY-1",
                ResourceName = "Red Clay Championship Court 1",
                KindCode = "Tennis",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1595435934249-5df7ed86e1c0?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconTennisFacilityId,
                FacilityCode = "TENNIS-01",
                FacilityName = "Championship Tennis Center",
                ResourceCode = "TENNIS-HARD-2",
                ResourceName = "Hard Championship Tennis Court 2",
                KindCode = "Tennis",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = new Guid("88112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "AQUA-FALCON",
                FacilityName = "Falcons Wellness & Swimming Pavilion",
                ResourceCode = "FALCON-POOL-1",
                ResourceName = "Falcons Luxury 25m Heated Swimming Pool",
                KindCode = "Swimming",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1576013551627-0cc20b96c2a7?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = new Guid("99112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "BEACH-VOLLEY",
                FacilityName = "Falcons Beach Sports Pavilion",
                ResourceCode = "FALCON-BEACH-VB",
                ResourceName = "Falcons Beach Volleyball Sand Court",
                KindCode = "Volleyball",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = new Guid("aa112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "FIT-FALCON",
                FacilityName = "Falcons Elite Conditioning Center",
                ResourceCode = "FALCON-GYM-1",
                ResourceName = "Desert Falcons CrossFit & Conditioning Box",
                KindCode = "CrossFit/Gym",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
        ];
}
