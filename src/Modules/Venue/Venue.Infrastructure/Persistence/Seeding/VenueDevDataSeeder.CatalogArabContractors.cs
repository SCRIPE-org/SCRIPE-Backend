using Core.Infrastructure.Architecture;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static IEnumerable<SeedResourceConfig> GetArabContractorsResourceConfigs() =>
        [
            // ── ARAB CONTRACTORS FC (Nasr City Main Campus — Othman Ahmed Othman Stadium) ──
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsMainSiteId,
                VenueCode = "ACFC-NASR",
                VenueName =
                    "Othman Ahmed Othman Stadium Campus / ستاد عثمان أحمد عثمان (مدينة نصر)",
                FacilityId = DevSeedConstants.ArabContractorsStadiumFacilityId,
                FacilityCode = "ACFC-STAD-01",
                FacilityName = "Othman Ahmed Othman Main Stadium / الملعب الرئيسي بستاد المقاولون",
                ResourceId = DevSeedConstants.ArabContractorsPitch11v11Id,
                ResourceCode = "ACFC-PITCH-11V11",
                ResourceName = "Stadium Pitch 1 (11v11 FIFA Pro Turf)",
                KindCode = "Football",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1529900748604-07564a03e7a6?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsMainSiteId,
                VenueCode = "ACFC-NASR",
                VenueName =
                    "Othman Ahmed Othman Stadium Campus / ستاد عثمان أحمد عثمان (مدينة نصر)",
                FacilityId = DevSeedConstants.ArabContractorsTrainingFacilityId,
                FacilityCode = "ACFC-TRAIN-01",
                FacilityName = "El-Gabal El-Akhdar Academy Pitches / ملاعب أكاديمية الجبل الأخضر",
                ResourceId = DevSeedConstants.ArabContractorsPitch7v7Id,
                ResourceCode = "ACFC-PITCH-7V7",
                ResourceName = "Academy Pitch B (7v7 Floodlit Hybrid Turf)",
                KindCode = "7-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcQmIfgRRmFGoCe2Djf5LkbI-iOxatd3LbTiUzaCd7qA7w&s=10",
            },
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsMainSiteId,
                VenueCode = "ACFC-NASR",
                VenueName =
                    "Othman Ahmed Othman Stadium Campus / ستاد عثمان أحمد عثمان (مدينة نصر)",
                FacilityId = DevSeedConstants.ArabContractorsTrainingFacilityId,
                FacilityCode = "ACFC-TRAIN-01",
                FacilityName = "El-Gabal El-Akhdar Academy Pitches / ملاعب أكاديمية الجبل الأخضر",
                ResourceId = DevSeedConstants.ArabContractorsPitch5v5Id,
                ResourceCode = "ACFC-PITCH-5V5",
                ResourceName = "Nasr City 5-a-side Technical Cage",
                KindCode = "5-a-side",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1575361204480-aadea25e6e68?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsMainSiteId,
                VenueCode = "ACFC-NASR",
                VenueName =
                    "Othman Ahmed Othman Stadium Campus / ستاد عثمان أحمد عثمان (مدينة نصر)",
                FacilityId = DevSeedConstants.ArabContractorsAquaticsFacilityId,
                FacilityCode = "ACFC-AQUA-01",
                FacilityName = "Mokawloon Olympic Aquatics Complex / مجمع السباحة الأولمبي",
                ResourceId = DevSeedConstants.ArabContractorsOlympicPoolId,
                ResourceCode = "ACFC-POOL-50M",
                ResourceName = "Arab Contractors 50m Olympic Swimming Pool",
                KindCode = "Swimming",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcQwwqijfz7KbsSJCPoFNNoPFQkQDTFfLkATIFBOv4JusQ&s=10",
            },
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsMainSiteId,
                VenueCode = "ACFC-NASR",
                VenueName =
                    "Othman Ahmed Othman Stadium Campus / ستاد عثمان أحمد عثمان (مدينة نصر)",
                FacilityId = DevSeedConstants.ArabContractorsFitnessFacilityId,
                FacilityCode = "ACFC-GYM-01",
                FacilityName = "First Team Performance & Conditioning Gym / صالة الإعداد البدني",
                ResourceId = DevSeedConstants.ArabContractorsConditioningGymId,
                ResourceCode = "ACFC-GYM-PERF",
                ResourceName = "Arab Contractors Conditioning & Recovery Gym",
                KindCode = "CrossFit/Gym",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1517838277536-f5f99be501cd?auto=format&fit=crop&w=1200&q=80",
            },
            // ── ARAB CONTRACTORS FC (5th Settlement Branch) ──
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsEastSiteId,
                VenueCode = "ACFC-TAGAMOA",
                VenueName = "Arab Contractors 5th Settlement Branch / فرع التجمع الخامس",
                FacilityId = DevSeedConstants.ArabContractorsPadelFacilityId,
                FacilityCode = "ACFC-PADEL-01",
                FacilityName = "5th Settlement Padel Arena / ملاعب بادل التجمع الخامس",
                ResourceId = DevSeedConstants.ArabContractorsPadelCourt1Id,
                ResourceCode = "ACFC-PADEL-1",
                ResourceName = "5th Settlement Panoramic Padel Court 1",
                KindCode = "Padel",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1626248801379-51a0748a5f96?auto=format&fit=crop&w=1200&q=80",
            },
            new()
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SiteId = DevSeedConstants.ArabContractorsEastSiteId,
                VenueCode = "ACFC-TAGAMOA",
                VenueName = "Arab Contractors 5th Settlement Branch / فرع التجمع الخامس",
                FacilityId = DevSeedConstants.ArabContractorsPadelFacilityId,
                FacilityCode = "ACFC-PADEL-01",
                FacilityName = "5th Settlement Padel Arena / ملاعب بادل التجمع الخامس",
                ResourceId = DevSeedConstants.ArabContractorsPadelCourt2Id,
                ResourceCode = "ACFC-PADEL-2",
                ResourceName = "5th Settlement Panoramic Padel Court 2",
                KindCode = "Padel",
                TimeZone = "Africa/Cairo",
                ImageUrl =
                    "https://images.unsplash.com/photo-1599474924187-334a4ae5bd3c?auto=format&fit=crop&w=1200&q=80",
            },
        ];
}
