using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetExpandedSportsResourceConfigs() =>
        [
            // ── ADDITIONAL 16+ SPORTS EXPANSIONS ──
            // Ahly Expansions (7-a-side, Badminton, Table Tennis, Handball, Martial Arts Dojo)
            new()
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyEastSiteId,
                VenueCode = "AHLY-ZAYED",
                VenueName = "Al-Ahly Sheikh Zayed Community Club / فرع النادي الأهلي بالشيخ زايد",
                FacilityId = DevSeedConstants.AhlyZayedPadelFacilityId,
                FacilityCode = "ZAYED-OUTDOOR",
                FacilityName = "Sheikh Zayed Outdoor Sports Complex",
                ResourceCode = "PITCH-7A-AHLY",
                ResourceName = "Zayed Floodlit 7-a-side AstroTurf Pitch",
                KindCode = "7-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1574629810360-7efbbe195018?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "BADMINTON-AHLY-1",
                ResourceName = "Al-Ahly Indoor Badminton Arena 1",
                KindCode = "Badminton",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "AHLY-TABLETENNIS-1",
                ResourceName = "Al-Ahly Table Tennis Champions Arena (Table 1)",
                KindCode = "Table Tennis",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1609710228159-0fa9bd7c0827?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "AHLY-HANDBALL-1",
                ResourceName = "Prince Abdullah Al-Faisal Handball Hall",
                KindCode = "Handball",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "AHLY-DOJO-1",
                ResourceName = "Al-Ahly Martial Arts & Judo Championship Dojo",
                KindCode = "Martial Arts",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // City FC Expansions (Badminton, Handball)
            new()
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-CAMPUS",
                VenueName = "Etihad Performance Campus",
                FacilityId = DevSeedConstants.CityIndoorDomeFacilityId,
                FacilityCode = "DOME-01",
                FacilityName = "Indoor Academy Training Dome",
                ResourceCode = "CITY-BADMINTON-1",
                ResourceName = "Etihad Indoor Arena Badminton Court",
                KindCode = "Badminton",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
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
                ResourceCode = "CITY-HANDBALL-1",
                ResourceName = "Etihad Academy Olympic Handball Arena",
                KindCode = "Handball",
                TimeZone = "Europe/London",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?auto=format&fit=crop&w=1200&q=80",
            },
            // Desert Falcons Expansions (Pickleball, Martial Arts Dojo)
            new()
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-PARK",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconRacquetFacilityId,
                FacilityCode = "PADEL-HUB",
                FacilityName = "Panoramic Padel Courts Pavilion",
                ResourceCode = "FALCON-PICKLE-1",
                ResourceName = "Dubai Desert Championship Pickleball Court 1",
                KindCode = "Pickleball",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1627916607164-7b20241db935?auto=format&fit=crop&w=1200&q=80",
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
                ResourceCode = "FALCON-DOJO-1",
                ResourceName = "Dubai Desert MMA & Karate Pavilion",
                KindCode = "Martial Arts",
                TimeZone = "Asia/Dubai",
                ImageUrl =
                    "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // Apex Champions Expansions (Badminton, Pickleball, Martial Arts Dojo)
            new()
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-AQUATICS",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = new Guid("dd112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "COURTS-APEX",
                FacilityName = "Apex Racquet & Ball Pavilion",
                ResourceCode = "APEX-BADMINTON-1",
                ResourceName = "Apex Fieldhouse Badminton Court 1",
                KindCode = "Badminton",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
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
                ResourceCode = "APEX-PICKLE-1",
                ResourceName = "Apex Hill Country Championship Pickleball Court",
                KindCode = "Pickleball",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1627916607164-7b20241db935?auto=format&fit=crop&w=1200&q=80",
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
                ResourceCode = "APEX-DOJO-1",
                ResourceName = "Apex Combat Sports & Gracie Jiu-Jitsu Mat",
                KindCode = "Martial Arts",
                TimeZone = "America/Chicago",
                ImageUrl =
                    "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // Alexandria Community Expansions (7-a-side, Table Tennis)
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = DevSeedConstants.CommunityFiveASideFacilityId,
                FacilityCode = "FIVE-A-SIDE",
                FacilityName = "Stanley 5-a-side Artificial Pitches",
                ResourceCode = "COMM-7A-1",
                ResourceName = "Stanley Community 7-a-side Floodlit Pitch",
                KindCode = "7-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1574629810360-7efbbe195018?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-STANLEY",
                VenueName = "Alexandria Community Sports Grounds (Stanley)",
                FacilityId = DevSeedConstants.CommunityHubFacilityId,
                FacilityCode = "COMM-01",
                FacilityName = "Multi-Purpose Grass Turf",
                ResourceCode = "COMM-TABLETENNIS-1",
                ResourceName = "Stanley Coast Community Table Tennis Hall",
                KindCode = "Table Tennis",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1609710228159-0fa9bd7c0827?auto=format&fit=crop&w=1200&q=80",
            },
        ];
}
