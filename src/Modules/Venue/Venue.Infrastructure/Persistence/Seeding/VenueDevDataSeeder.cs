using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Venue module.
/// Seeds comprehensive multi-facility sites, schedulable resources (FIFA pitches, panoramic padel courts,
/// Olympic pools, squash courts, running tracks), availability windows, multi-state reservations,
/// active checkout holds, and maintenance blackouts.
/// </summary>
public class VenueDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Venue";
    public int Order => 50;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("VenueDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VenueDbContext>();

        // ═════════════════════════════════════════════════════════════════════
        // 1. MULTI-SITE, MULTI-FACILITY, MULTI-RESOURCE HIERARCHY
        // ═════════════════════════════════════════════════════════════════════
        var resourceConfigs = new[]
        {
            // ── AL-AHLY (Gezira Olympic Campus) ──
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "PITCH-11V11",
                ResourceName = "Pitch 1 (11v11 FIFA Grade Natural Turf)",
                KindCode = "Football",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "TRACK-400M",
                ResourceName = "Athletics 400m Olympic Track",
                KindCode = "Running/Athletics",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyTrainingFacilityId,
                FacilityCode = "TRAIN-02",
                FacilityName = "Training Pitch B Complex / مجمع ملاعب التدريب (ب)",
                ResourceCode = "PITCH-TRAIN-B",
                ResourceName = "Natural Turf Training Pitch B",
                KindCode = "Football",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyTrainingFacilityId,
                FacilityCode = "TRAIN-02",
                FacilityName = "Training Pitch B Complex / مجمع ملاعب التدريب (ب)",
                ResourceCode = "PITCH-5A-AHLY",
                ResourceName = "Gezira 5-a-side Floodlit AstroTurf Pitch",
                KindCode = "5-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyAquaticsFacilityId,
                FacilityCode = "AQUA-01",
                FacilityName = "Olympic Aquatics Complex / مجمع حمامات السباحة الأولمبي",
                ResourceCode = "POOL-50M-AHLY",
                ResourceName = "Olympic 50m Swimming Pool (Lanes 1-8)",
                KindCode = "Swimming",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlySquashFacilityId,
                FacilityCode = "SQUASH-01",
                FacilityName = "Championship Squash Complex / مجمع الإسكواش الدولي",
                ResourceCode = "SQUASH-GLASS",
                ResourceName = "Center Glass Showcourt / الملعب الزجاجي الرئيسي",
                KindCode = "Squash",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1534438327276-14e5300c3a48?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlySquashFacilityId,
                FacilityCode = "SQUASH-01",
                FacilityName = "Championship Squash Complex / مجمع الإسكواش الدولي",
                ResourceCode = "SQUASH-STD-1",
                ResourceName = "Standard Squash Court 1",
                KindCode = "Squash",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1534438327276-14e5300c3a48?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = new Guid("44112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "ARENA-01",
                FacilityName = "Prince Abdullah Al-Faisal Arena / صالة الأمير عبد الله الفيصل",
                ResourceCode = "BASKETBALL-AHLY-1",
                ResourceName = "Al-Ahly Center Basketball Hardwood Arena",
                KindCode = "Basketball",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1519861531473-9200262188bf?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = new Guid("44112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "ARENA-01",
                FacilityName = "Prince Abdullah Al-Faisal Arena / صالة الأمير عبد الله الفيصل",
                ResourceCode = "VOLLEYBALL-AHLY-1",
                ResourceName = "Al-Ahly Championship Volleyball Hall",
                KindCode = "Volleyball",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-GEZIRA",
                VenueName = "Al-Ahly Olympic Campus (Gezira) / المقر الأولمبي بالجزيرة",
                FacilityId = new Guid("55112233-4455-6677-8899-aabbccddeeff"),
                FacilityCode = "FIT-01",
                FacilityName = "Olympic Conditioning & Fitness Center / صالة الإعداد البدني",
                ResourceCode = "GYM-AHLY-1",
                ResourceName = "Al-Ahly Olympic Conditioning Box & Gym",
                KindCode = "CrossFit/Gym",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            // ── AL-AHLY (Sheikh Zayed Branch) ──
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyEastSiteId,
                VenueCode = "AHLY-ZAYED",
                VenueName = "Al-Ahly Sheikh Zayed Sports Hub / فرع الشيخ زايد",
                FacilityId = DevSeedConstants.AhlyZayedPadelFacilityId,
                FacilityCode = "PADEL-ZAYED",
                FacilityName = "Zayed Padel Arena / ملاعب بادل الشيخ زايد",
                ResourceCode = "PADEL-ZAYED-1",
                ResourceName = "Zayed Panoramic Padel Court 1",
                KindCode = "Padel",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyEastSiteId,
                VenueCode = "AHLY-ZAYED",
                VenueName = "Al-Ahly Sheikh Zayed Sports Hub / فرع الشيخ زايد",
                FacilityId = DevSeedConstants.AhlyZayedPadelFacilityId,
                FacilityCode = "PADEL-ZAYED",
                FacilityName = "Zayed Padel Arena / ملاعب بادل الشيخ زايد",
                ResourceCode = "PADEL-ZAYED-2",
                ResourceName = "Zayed Panoramic Padel Court 2",
                KindCode = "Padel",
                TimeZone = "Africa/Cairo",
                ImageUrl = "https://images.unsplash.com/photo-1599474924187-334a4ae5bd3c?auto=format&fit=crop&w=1200&q=80",
            },
            // ── MANCHESTER CITY FC GROUNDS ──
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            // ── DESERT FALCONS CLUB (Dubai) ──
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1599474924187-334a4ae5bd3c?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1595435934249-5df7ed86e1c0?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1576013551627-0cc20b96c2a7?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            // ── APEX CHAMPIONS CENTER (USA) ──
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1576013551627-0cc20b96c2a7?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1519861531473-9200262188bf?auto=format&fit=crop&w=1200&q=80",
            },
            // ── ALEXANDRIA COMMUNITY SPORTS ──
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1546519638-68e109498ffc?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            // ── ADDITIONAL 16+ SPORTS EXPANSIONS ──
            // Ahly Expansions (7-a-side, Badminton, Table Tennis, Handball, Martial Arts Dojo)
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1574629810360-7efbbe195018?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1609710228159-0fa9bd7c0827?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // City FC Expansions (Badminton, Handball)
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?auto=format&fit=crop&w=1200&q=80",
            },
            // Desert Falcons Expansions (Pickleball, Martial Arts Dojo)
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1627916607164-7b20241db935?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // Apex Champions Expansions (Badminton, Pickleball, Martial Arts Dojo)
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1626224583764-f87db24ac4ea?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1627916607164-7b20241db935?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1555597673-b21d5c935865?auto=format&fit=crop&w=1200&q=80",
            },
            // Alexandria Community Expansions (7-a-side, Table Tennis)
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1574629810360-7efbbe195018?auto=format&fit=crop&w=1200&q=80",
            },
            new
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
                ImageUrl = "https://images.unsplash.com/photo-1609710228159-0fa9bd7c0827?auto=format&fit=crop&w=1200&q=80",
            },
        };

        var resourceMap = new Dictionary<string, SchedulableResource>();

        foreach (var rc in resourceConfigs)
        {
            // 1. Venue Profile
            var venue = await context
                .VenueProfiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(v => v.SiteId == rc.SiteId && v.TenantId == rc.TenantId, ct);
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
                .FirstOrDefaultAsync(f => f.Id == rc.FacilityId, ct);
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
                    Id = Guid.NewGuid(),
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

        // ═════════════════════════════════════════════════════════════════════
        // 2. SEED MULTI-STATE REALISTIC RESERVATIONS ACROSS ALL LIFECYCLES
        // ═════════════════════════════════════════════════════════════════════
        await SeedReservationsAsync(context, resourceMap, logger, ct);
        await SeedExpandedReservationsAsync(context, resourceMap, logger, ct);

        // ═════════════════════════════════════════════════════════════════════
        // 3. SEED BLACKOUTS & MAINTENANCE BLOCKS
        // ═════════════════════════════════════════════════════════════════════
        await SeedBlackoutsAndMaintenanceAsync(context, resourceMap, logger, ct);

        logger.LogInformation(
            "Venue dev test data seeding completed successfully with full multi-facility portfolio ✅"
        );
    }

    private static async Task SeedReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var today = now.Date;

        // ─────────────────────────────────────────────────────────────────────
        // AL-AHLY SC RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("PITCH-11V11", out var ahlyPitch))
        {
            // 1. Live Active In-Progress Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1001",
                ahlyPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                ReservationStatus.CheckedIn,
                ct
            );

            // 2. Future Confirmed Prime-Time Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1002",
                ahlyPitch.Id,
                today.AddDays(1).AddHours(19),
                today.AddDays(1).AddHours(21),
                DevSeedConstants.AthleteOmarPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.Confirmed,
                ct
            );

            // 3. Historical Completed Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1003",
                ahlyPitch.Id,
                today.AddDays(-3).AddHours(18),
                today.AddDays(-3).AddHours(20),
                new Guid("5b6c7d8e-9f01-4122-8334-b2c3d4e5f6a7"), // Shenawy
                new Guid("3a4b5c6d-7e8f-4011-9223-a1b2c3d4e5f6"), // Khatib
                new Guid("3a4b5c6d-7e8f-4011-9223-a1b2c3d4e5f6"),
                ReservationStatus.Completed,
                ct
            );

            // 4. Pending Booking Request
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1004",
                ahlyPitch.Id,
                today.AddDays(4).AddHours(16),
                today.AddDays(4).AddHours(18),
                new Guid("7c8d9e0f-1a23-4233-9445-c3d4e5f6a7b8"), // Ashour
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.Requested,
                ct
            );
        }

        if (resources.TryGetValue("SQUASH-GLASS", out var ahlySquash))
        {
            // 5. Confirmed Squash Semi-Final
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1005",
                ahlySquash.Id,
                today.AddDays(2).AddHours(18),
                today.AddDays(2).AddHours(19).AddMinutes(30),
                new Guid("3d4e5f6a-7b82-4788-9990-b8c9d0e1f2a3"), // Nouran Gohar
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"), // Hany Soliman
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                ReservationStatus.Confirmed,
                ct
            );

            // 6. Active Checkout Hold with 15-minute countdown!
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1006",
                ahlySquash.Id,
                today.AddDays(3).AddHours(20),
                today.AddDays(3).AddHours(21).AddMinutes(30),
                new Guid("2c3d4e5f-6a71-4677-8889-a7b8c9d0e1f2"), // Youssef Soliman
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                "dev_hold_ahly_1006",
                ct
            );
        }

        if (resources.TryGetValue("PADEL-ZAYED-1", out var zayedPadel))
        {
            // 7a. Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1009",
                zayedPadel.Id,
                now.AddMinutes(-40),
                now.AddMinutes(50),
                DevSeedConstants.AthleteOmarPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.CheckedIn,
                ct
            );

            // 7. Confirmed Padel Evening Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1007",
                zayedPadel.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21).AddMinutes(30),
                DevSeedConstants.AthleteOmarPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.Confirmed,
                ct
            );

            // 8. Cancelled Padel Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1008",
                zayedPadel.Id,
                today.AddDays(-1).AddHours(17),
                today.AddDays(-1).AddHours(18).AddMinutes(30),
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                ReservationStatus.Cancelled,
                ct
            );
        }

        if (resources.TryGetValue("PADEL-ZAYED-2", out var zayedPadel2))
        {
            // Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1010",
                zayedPadel2.Id,
                now.AddMinutes(-20),
                now.AddMinutes(70),
                new Guid("7c8d9e0f-1a23-4233-9445-c3d4e5f6a7b8"), // Ashour
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1011",
                zayedPadel2.Id,
                today.AddDays(1).AddHours(18),
                today.AddDays(1).AddHours(19).AddMinutes(30),
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        if (resources.TryGetValue("PITCH-7A-AHLY", out var zayedPitch7))
        {
            // Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1012",
                zayedPitch7.Id,
                now.AddMinutes(-15),
                now.AddMinutes(75),
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1013",
                zayedPitch7.Id,
                today.AddDays(1).AddHours(19),
                today.AddDays(1).AddHours(21),
                DevSeedConstants.AthleteOmarPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // MANCHESTER CITY FC GROUNDS RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("CITY-P1", out var cityPitch))
        {
            // 9a. Live Active Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2000",
                cityPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("7b8c9d0e-1f26-4122-9334-f2a3b4c5d6e7"), // Haaland
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"), // Pep
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"), // Etihad
                ReservationStatus.CheckedIn,
                ct
            );

            // 9. Confirmed First Team Tactical Training
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2001",
                cityPitch.Id,
                today.AddDays(1).AddHours(10),
                today.AddDays(1).AddHours(12),
                new Guid("6a7b8c9d-0e15-4011-8223-e1f2a3b4c5d6"), // De Bruyne
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"), // Pep
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"), // Etihad
                ReservationStatus.Confirmed,
                ct
            );

            // 10. Completed Premier Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2002",
                cityPitch.Id,
                today.AddDays(-4).AddHours(15),
                today.AddDays(-4).AddHours(17),
                new Guid("7b8c9d0e-1f26-4122-9334-f2a3b4c5d6e7"), // Haaland
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"),
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"),
                ReservationStatus.Completed,
                ct
            );
        }

        if (resources.TryGetValue("CITY-INDOOR-4G", out var cityIndoor))
        {
            // 11. Youth Academy Match (Leo Walker)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2003",
                cityIndoor.Id,
                today.AddDays(2).AddHours(16),
                today.AddDays(2).AddHours(18),
                new Guid("0e1f2a3b-4c59-4455-8667-c5d6e7f8a9b0"), // Leo Walker
                new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"), // Marcus Walker
                new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"),
                ReservationStatus.Confirmed,
                ct
            );

            // 12. Active Checkout Hold for City Grounds
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2004",
                cityIndoor.Id,
                today.AddDays(3).AddHours(18),
                today.AddDays(3).AddHours(20),
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                DevSeedConstants.CoachTarekPartyId,
                "dev_hold_city_2004",
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // DESERT FALCONS CLUB RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("COURT-PADEL-1", out var falconCenterCourt))
        {
            // 13. Live In-Progress Exhibition Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3001",
                falconCenterCourt.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("3b4c5d6e-7f82-4788-9990-f8a9b0c1d2e3"), // Belasteguín
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"), // Rashid Al-Nuaimi
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                ReservationStatus.CheckedIn,
                ct
            );

            // 14. Confirmed Gold Series Pro Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3002",
                falconCenterCourt.Id,
                today.AddDays(1).AddHours(18),
                today.AddDays(1).AddHours(19).AddMinutes(30),
                new Guid("4c5d6e7f-8a93-4899-8001-a9b0c1d2e3f4"), // Paula Josemaría
                DevSeedConstants.CoachKarimPartyId,
                DevSeedConstants.CoachKarimPartyId,
                ReservationStatus.Confirmed,
                ct
            );

            // 15. Active Checkout Hold on Center Court
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3003",
                falconCenterCourt.Id,
                today.AddDays(2).AddHours(20),
                today.AddDays(2).AddHours(21).AddMinutes(30),
                DevSeedConstants.AthleteOmarPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                DevSeedConstants.ParentFaroukPartyId,
                "dev_hold_falcon_3003",
                ct
            );
        }

        if (resources.TryGetValue("TENNIS-CLAY-1", out var falconTennis))
        {
            // 16. Confirmed Tennis Clay Court Booking
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3004",
                falconTennis.Id,
                today.AddDays(1).AddHours(17),
                today.AddDays(1).AddHours(18).AddMinutes(30),
                new Guid("5d6e7f8a-9b04-4900-9112-b0c1d2e3f4a5"), // Mariam Al-Maktoum
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                ReservationStatus.Confirmed,
                ct
            );

            // 17. Requested Private Training
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3005",
                falconTennis.Id,
                today.AddDays(3).AddHours(9),
                today.AddDays(3).AddHours(10).AddMinutes(30),
                DevSeedConstants.CoachKarimPartyId,
                DevSeedConstants.CoachKarimPartyId,
                DevSeedConstants.CoachKarimPartyId,
                ReservationStatus.Requested,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // APEX CHAMPIONS CENTER RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("LANE-COMP-1", out var apexLanes))
        {
            // 18. Live Morning Swim (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4001",
                apexLanes.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("9b0c1d2e-3f48-4344-9556-f4a5b6c7d8e9"), // Michael Foster
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"), // Coach Bob
                new Guid("3f4a5b6c-7d82-4788-9990-d8e9f0a1b2c3"), // Speedo
                ReservationStatus.CheckedIn,
                ct
            );

            // 19. Confirmed Distance Training Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4002",
                apexLanes.Id,
                today.AddDays(1).AddHours(8),
                today.AddDays(1).AddHours(10),
                new Guid("0c1d2e3f-4a59-4455-8667-a5b6c7d8e9f0"), // Katie Ledecky
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"),
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"),
                ReservationStatus.Confirmed,
                ct
            );

            // 20. Physio Sarah Jenkins Hydro Rehabilitation
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4003",
                apexLanes.Id,
                today.AddDays(2).AddHours(14),
                today.AddDays(2).AddHours(15).AddMinutes(30),
                DevSeedConstants.PhysioSarahPartyId,
                DevSeedConstants.PhysioSarahPartyId,
                DevSeedConstants.PhysioSarahPartyId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // ALEXANDRIA COMMUNITY SPORTS RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("COMM-PITCH", out var commPitch))
        {
            // 21a. Live Community Championship Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5000",
                commPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("4a5b6c7d-8e93-4899-8001-e9f0a1b2c3d4"), // El-Hadary
                new Guid("8e9f0a1b-2c37-4233-8445-c3d4e5f6a7b8"), // Foundation
                ReservationStatus.CheckedIn,
                ct
            );

            // 21. Confirmed Community Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5001",
                commPitch.Id,
                today.AddDays(1).AddHours(16),
                today.AddDays(1).AddHours(18),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("4a5b6c7d-8e93-4899-8001-e9f0a1b2c3d4"), // El-Hadary
                new Guid("8e9f0a1b-2c37-4233-8445-c3d4e5f6a7b8"), // Foundation
                ReservationStatus.Confirmed,
                ct
            );

            // 22. Completed Youth League Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5002",
                commPitch.Id,
                today.AddDays(-2).AddHours(17),
                today.AddDays(-2).AddHours(19),
                new Guid("7d8e9f0a-1b26-4122-9334-b2c3d4e5f6a7"), // Nour Said
                new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"), // Kareem Said
                new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"),
                ReservationStatus.Completed,
                ct
            );
        }

        if (resources.TryGetValue("COMM-5A-A", out var comm5A))
        {
            // 23. Active Checkout Hold for 5-a-side Pitch
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5003",
                comm5A.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"),
                "dev_hold_comm_5003",
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded multi-state reservations across all operational tenants");
    }

    private static async Task SeedReservationAsync(
        VenueDbContext context,
        Guid tenantId,
        string resNumber,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid customerId,
        Guid bookerId,
        Guid payerId,
        ReservationStatus targetStatus,
        CancellationToken ct
    )
    {
        var existing = await context
            .Reservations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ReservationNumber == resNumber, ct);
        if (existing != null)
        {
            existing.RequestedStartUtc = startUtc;
            existing.RequestedEndUtc = endUtc;
            context.Entry(existing).Property(nameof(Reservation.Status)).CurrentValue =
                targetStatus;
            return;
        }

        var res = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = resNumber,
            ResourceId = resourceId,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = 1,
            CustomerPartyId = customerId,
            BookerPartyId = bookerId,
            PayerPartyId = payerId,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
        };

        // Transition through legitimate lifecycle path
        switch (targetStatus)
        {
            case ReservationStatus.Draft:
                break;
            case ReservationStatus.Requested:
                res.TransitionTo(ReservationStatus.Requested);
                break;
            case ReservationStatus.Held:
                res.TransitionTo(ReservationStatus.Held);
                break;
            case ReservationStatus.Confirmed:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                break;
            case ReservationStatus.CheckedIn:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                res.TransitionTo(ReservationStatus.CheckedIn);
                break;
            case ReservationStatus.Completed:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                res.TransitionTo(ReservationStatus.CheckedIn);
                res.TransitionTo(ReservationStatus.Completed);
                break;
            case ReservationStatus.Cancelled:
                res.TransitionTo(ReservationStatus.Cancelled);
                break;
            case ReservationStatus.Rejected:
                res.TransitionTo(ReservationStatus.Requested);
                res.TransitionTo(ReservationStatus.Rejected);
                break;
            default:
                break;
        }

        await context.Reservations.AddAsync(res, ct);
    }

    private static async Task SeedHeldReservationWithHoldAsync(
        VenueDbContext context,
        Guid tenantId,
        string resNumber,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid customerId,
        Guid bookerId,
        Guid payerId,
        string holdKey,
        CancellationToken ct
    )
    {
        var existing = await context
            .Reservations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ReservationNumber == resNumber, ct);
        Guid reservationId;
        if (existing != null)
        {
            existing.RequestedStartUtc = startUtc;
            existing.RequestedEndUtc = endUtc;
            context.Entry(existing).Property(nameof(Reservation.Status)).CurrentValue =
                ReservationStatus.Held;
            reservationId = existing.Id;
        }
        else
        {
            reservationId = Guid.NewGuid();
            var res = new Reservation
            {
                Id = reservationId,
                TenantId = tenantId,
                ReservationNumber = resNumber,
                ResourceId = resourceId,
                RequestedStartUtc = startUtc,
                RequestedEndUtc = endUtc,
                Quantity = 1,
                CustomerPartyId = customerId,
                BookerPartyId = bookerId,
                PayerPartyId = payerId,
                CreatedAt = DateTime.UtcNow,
            };
            res.TransitionTo(ReservationStatus.Held);
            await context.Reservations.AddAsync(res, ct);
        }

        var existingHold = await context
            .BookingHolds.IgnoreQueryFilters()
            .FirstOrDefaultAsync(h => h.IdempotencyKey == holdKey, ct);
        if (existingHold != null)
        {
            existingHold.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            existingHold.Status = BookingHoldStatus.Active;
        }
        else
        {
            await context.BookingHolds.AddAsync(
                new BookingHold
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ReservationId = reservationId,
                    IdempotencyKey = holdKey,
                    Status = BookingHoldStatus.Active,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
    }

    private static async Task SeedExpandedReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingReservations = await context
            .Reservations.IgnoreQueryFilters()
            .Where(r => r.ReservationNumber.StartsWith("RES-"))
            .ToDictionaryAsync(r => r.ReservationNumber, ct);

        var existingHolds = await context
            .BookingHolds.IgnoreQueryFilters()
            .Where(h => h.IdempotencyKey != null && h.IdempotencyKey.StartsWith("hold-"))
            .ToDictionaryAsync(h => h.IdempotencyKey!, ct);

        var now = DateTime.UtcNow;
        var today = now.Date;

        var newReservations = new List<Reservation>();
        var newHolds = new List<BookingHold>();

        int resourceIndex = 0;
        foreach (var (resCode, resource) in resources)
        {
            resourceIndex++;
            var tenantId = resource.TenantId ?? DevSeedConstants.AhlyTenantId;
            bool isLiveInUse = (resourceIndex % 5) != 0;

            // Generate 50 slots per resource across lifecycles:
            // 0..24: Past Completed (25 slots)
            // 25..28: Past Cancelled (4 slots)
            // 29..30: Past Rejected (2 slots)
            // 31: Today live in-progress (CheckedIn on ~80% of courts) or active hold (Held)
            // 32..34: Today Confirmed upcoming non-overlapping
            // 35..36: Today Past completed earlier today
            // 37: Today Held with 15-min countdown
            // 38: Today Late night Confirmed
            // 39..45: Future Confirmed days 1-7 (7 slots)
            // 46..49: Future Requested days 8-12 (4 slots)

            for (int slot = 0; slot < 50; slot++)
            {
                var resNumber = $"RES-{resCode}-{slot + 1:D3}";

                DateTime startUtc;
                DateTime endUtc;
                ReservationStatus status;

                if (slot < 25)
                {
                    int dayOffset = -58 + (slot * 2);
                    int startHour = 8 + ((slot * 3) % 12);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Completed;
                }
                else if (slot >= 25 && slot <= 28)
                {
                    int dayOffset = -20 + ((slot - 25) * 4);
                    int startHour = 10 + (slot % 6);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(1.5);
                    status = ReservationStatus.Cancelled;
                }
                else if (slot == 29 || slot == 30)
                {
                    startUtc = today.AddDays(-4 + (slot - 29)).AddHours(14);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Rejected;
                }
                else if (slot == 31)
                {
                    if (isLiveInUse)
                    {
                        startUtc = now.AddMinutes(-35);
                        endUtc = now.AddMinutes(55);
                        status = ReservationStatus.CheckedIn;
                    }
                    else
                    {
                        startUtc = now.AddMinutes(10);
                        endUtc = now.AddMinutes(100);
                        status = ReservationStatus.Held;
                    }
                }
                else if (slot == 32)
                {
                    startUtc = now.AddMinutes(60);
                    endUtc = now.AddMinutes(150);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 33)
                {
                    startUtc = now.AddMinutes(155);
                    endUtc = now.AddMinutes(245);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 34)
                {
                    startUtc = now.AddMinutes(250);
                    endUtc = now.AddMinutes(340);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 35)
                {
                    startUtc = now.AddMinutes(-180);
                    endUtc = now.AddMinutes(-90);
                    status = ReservationStatus.Completed;
                }
                else if (slot == 36)
                {
                    startUtc = now.AddMinutes(-300);
                    endUtc = now.AddMinutes(-200);
                    status = ReservationStatus.Completed;
                }
                else if (slot == 37)
                {
                    startUtc = now.AddMinutes(345);
                    endUtc = now.AddMinutes(435);
                    status = ReservationStatus.Held;
                }
                else if (slot == 38)
                {
                    startUtc = now.AddMinutes(440);
                    endUtc = now.AddMinutes(530);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot >= 39 && slot <= 45)
                {
                    int dayOffset = (slot - 38);
                    int startHour = 9 + ((slot * 2) % 11);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Confirmed;
                }
                else
                {
                    int dayOffset = (slot - 45 + 7);
                    int startHour = 16 + (slot % 4);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(1.5);
                    status = ReservationStatus.Requested;
                }

                // Deterministic party contacts
                Guid custId;
                Guid bookerId;
                Guid payerId;

                int partyPattern = (resourceIndex * 7 + slot) % 4;
                if (partyPattern == 0)
                {
                    // Youth Athlete booking (Cust = minor 1..80, Booker/Payer = parent 81..160)
                    int minorIdx = ((resourceIndex + slot) % 80) + 1;
                    int parentIdx = minorIdx + 80;
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", minorIdx);
                    bookerId = DevSeedConstants.CreateDeterministicGuid(
                        tenantId,
                        "person",
                        parentIdx
                    );
                    payerId = bookerId;
                }
                else if (partyPattern == 1)
                {
                    // Adult competitive member (Cust/Booker/Payer = adult 161..240)
                    int adultIdx = 161 + ((resourceIndex + slot) % 80);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", adultIdx);
                    bookerId = custId;
                    payerId = custId;
                }
                else if (partyPattern == 2)
                {
                    // Senior VIP / Corporate (Cust/Booker/Payer = VIP 241..280)
                    int vipIdx = 241 + ((resourceIndex + slot) % 40);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", vipIdx);
                    bookerId = custId;
                    payerId = custId;
                }
                else
                {
                    // Corporate / Academy Org (Cust/Booker/Payer = org 1..50)
                    int orgIdx = 1 + ((resourceIndex + slot) % 50);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "org", orgIdx);
                    bookerId = custId;
                    payerId = custId;
                }

                var holdKey = $"hold-{tenantId:N}-{resNumber}";

                if (existingReservations.TryGetValue(resNumber, out var existingRes))
                {
                    existingRes.RequestedStartUtc = startUtc;
                    existingRes.RequestedEndUtc = endUtc;
                    context.Entry(existingRes).Property(nameof(Reservation.Status)).CurrentValue =
                        status;

                    if (status == ReservationStatus.Held)
                    {
                        if (existingHolds.TryGetValue(holdKey, out var existingHold))
                        {
                            existingHold.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
                            existingHold.Status = BookingHoldStatus.Active;
                        }
                        else
                        {
                            newHolds.Add(
                                new BookingHold
                                {
                                    Id = Guid.NewGuid(),
                                    TenantId = tenantId,
                                    ReservationId = existingRes.Id,
                                    BookingRequestId = null,
                                    IdempotencyKey = holdKey,
                                    Status = BookingHoldStatus.Active,
                                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                                    CreatedAt = DateTime.UtcNow,
                                }
                            );
                        }
                    }
                    continue;
                }

                var res = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ReservationNumber = resNumber,
                    ResourceId = resource.Id,
                    RequestedStartUtc = startUtc,
                    RequestedEndUtc = endUtc,
                    Quantity = 1,
                    CustomerPartyId = custId,
                    BookerPartyId = bookerId,
                    PayerPartyId = payerId,
                    CreatedAt = startUtc.AddDays(-7),
                };

                switch (status)
                {
                    case ReservationStatus.Draft:
                        break;
                    case ReservationStatus.Requested:
                        res.TransitionTo(ReservationStatus.Requested);
                        break;
                    case ReservationStatus.Held:
                        res.TransitionTo(ReservationStatus.Held);
                        break;
                    case ReservationStatus.Confirmed:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        break;
                    case ReservationStatus.CheckedIn:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        res.TransitionTo(ReservationStatus.CheckedIn);
                        break;
                    case ReservationStatus.Completed:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        res.TransitionTo(ReservationStatus.CheckedIn);
                        res.TransitionTo(ReservationStatus.Completed);
                        break;
                    case ReservationStatus.Cancelled:
                        res.TransitionTo(ReservationStatus.Cancelled);
                        break;
                    case ReservationStatus.Rejected:
                        res.TransitionTo(ReservationStatus.Requested);
                        res.TransitionTo(ReservationStatus.Rejected);
                        break;
                }

                newReservations.Add(res);

                if (status == ReservationStatus.Held)
                {
                    newHolds.Add(
                        new BookingHold
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ReservationId = res.Id,
                            BookingRequestId = null,
                            IdempotencyKey = holdKey,
                            Status = BookingHoldStatus.Active,
                            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }
            }
        }

        if (newReservations.Count > 0)
        {
            await context.Reservations.AddRangeAsync(newReservations, ct);
        }
        if (newHolds.Count > 0)
        {
            await context.BookingHolds.AddRangeAsync(newHolds, ct);
        }
        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded/refreshed expanded multi-state reservations (new: {NewRes}, new holds: {NewHolds}) & synchronized active today slots ✅",
            newReservations.Count,
            newHolds.Count
        );
    }

    private static async Task SeedBlackoutsAndMaintenanceAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        // 1. Ahly Main Pitch Turf Aeration
        if (resources.TryGetValue("PITCH-11V11", out var ahlyPitch))
        {
            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.ResourceId == ahlyPitch.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        ResourceId = ahlyPitch.Id,
                        StartUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(6),
                        EndUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(10),
                        TimeZoneId = "Africa/Cairo",
                        HardBlock = true,
                        Reason =
                            "FIFA turf aeration, laser leveling, and seasonal irrigation system testing",
                        CreatedAt = DateTime.UtcNow.AddDays(-2),
                    },
                    ct
                );
            }
        }

        // 2. Falcons Center Court Glass Structural Inspection
        if (resources.TryGetValue("COURT-PADEL-1", out var falconCourt))
        {
            if (
                !await context
                    .Blackouts.IgnoreQueryFilters()
                    .AnyAsync(b => b.ResourceId == falconCourt.Id, ct)
            )
            {
                await context.Blackouts.AddAsync(
                    new Blackout
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.FalconTenantId,
                        ResourceId = falconCourt.Id,
                        StartUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(8),
                        EndUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(12),
                        TimeZoneId = "Asia/Dubai",
                        HardBlock = false,
                        Reason =
                            "Panoramic tempered glass structural inspection and LED illumination recalibration",
                        CreatedAt = DateTime.UtcNow.AddDays(-1),
                    },
                    ct
                );
            }
        }

        // 3. Apex Olympic Pool Filtration Backwash
        if (resources.TryGetValue("LANE-COMP-1", out var apexLane))
        {
            if (
                !await context
                    .MaintenanceBlocks.IgnoreQueryFilters()
                    .AnyAsync(m => m.ResourceId == apexLane.Id, ct)
            )
            {
                await context.MaintenanceBlocks.AddAsync(
                    new MaintenanceBlock
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ApexTenantId,
                        ResourceId = apexLane.Id,
                        StartUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(4),
                        EndUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(7),
                        TimeZoneId = "America/Chicago",
                        HardBlock = true,
                        Reason =
                            "Olympic pool filtration system backwash and automated chemical calibration",
                        CreatedAt = DateTime.UtcNow.AddDays(-3),
                    },
                    ct
                );
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded venue maintenance blocks and operational blackouts");
    }
}
