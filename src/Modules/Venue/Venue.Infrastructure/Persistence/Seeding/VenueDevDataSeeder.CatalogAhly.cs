using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetAhlyResourceConfigs() =>
        [
            // ── AL-AHLY (Gezira Olympic Campus) ──
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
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
                ResourceCode = "TRACK-400M",
                ResourceName = "Athletics 400m Olympic Track",
                KindCode = "Running/Athletics",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1461896836934-ffe607ba8211?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1519315901367-f34ff9154487?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1534438327276-14e5300c3a48?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1534438327276-14e5300c3a48?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1519861531473-9200262188bf?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1612872087720-bb876e2e67d1?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            // ── AL-AHLY (Sheikh Zayed Branch) ──
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new()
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
                ImageUrl =
                    "https://images.unsplash.com/photo-1599474924187-334a4ae5bd3c?auto=format&fit=crop&w=1200&q=80",
            },
        ];
}
