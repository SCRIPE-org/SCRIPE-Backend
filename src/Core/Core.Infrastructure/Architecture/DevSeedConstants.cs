namespace Core.Infrastructure.Architecture;

/// <summary>
/// Deterministic well-known identifiers and settings for development/test seeding.
/// Enables cross-module data linkage (e.g. Identity Tenants &lt;-&gt; Entitlements Subscriptions &lt;-&gt; Venue Facilities &lt;-&gt; Party Contacts).
/// </summary>
public static class DevSeedConstants
{
    // ── Standard Default Password ──
    public const string DefaultPassword = "P@ssw0rd";

    // ── Well-Known Tenant IDs ──
    public static readonly Guid AhlyTenantId = new("11111111-1111-1111-1111-111111111111");
    public static readonly Guid CityTenantId = new("22222222-2222-2222-2222-222222222222");
    public static readonly Guid FalconTenantId = new("33333333-3333-3333-3333-333333333333");
    public static readonly Guid ApexTenantId = new("44444444-4444-4444-4444-444444444444");
    public static readonly Guid CommunityTenantId = new("55555555-5555-5555-5555-555555555555");

    public static readonly IReadOnlyList<Guid> AllTenantIds =
    [
        AhlyTenantId,
        CityTenantId,
        FalconTenantId,
        ApexTenantId,
        CommunityTenantId
    ];

    // ── Well-Known Platform Admin IDs ──
    public static readonly Guid PlatformSuperAdminId = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid PlatformOpsAdminId = new("00000000-0000-0000-0000-000000000002");
    public static readonly Guid PlatformAuditorAdminId = new("00000000-0000-0000-0000-000000000003");

    // ── Well-Known Tenant Admin IDs ──
    public static readonly Guid AhlySuperAdminId = new("11111111-0000-0000-0000-000000000001");
    public static readonly Guid AhlyPendingAdminId = new("11111111-0000-0000-0000-000000000002");
    public static readonly Guid CitySuperAdminId = new("22222222-0000-0000-0000-000000000001");
    public static readonly Guid CityPendingAdminId = new("22222222-0000-0000-0000-000000000002");
    public static readonly Guid FalconSuperAdminId = new("33333333-0000-0000-0000-000000000001");
    public static readonly Guid ApexSuperAdminId = new("44444444-0000-0000-0000-000000000001");
    public static readonly Guid CommunitySuperAdminId = new("55555555-0000-0000-0000-000000000001");

    // ── Well-Known Cross-Tenant Shared Contact / Party IDs ──
    // 1. Head Coach (Ahly + City FC)
    public static readonly Guid CoachTarekPartyId = new("aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa");
    // 2. Sports Medicine & Physio Specialist (Falcon + Apex)
    public static readonly Guid PhysioSarahPartyId = new("aaaaaaaa-2222-2222-2222-aaaaaaaaaaaa");
    // 3. Multi-club Youth Athlete (Ahly + Falcon)
    public static readonly Guid AthleteOmarPartyId = new("aaaaaaaa-3333-3333-3333-aaaaaaaaaaaa");
    // 4. Equipment & Apparel Vendor Organization (Ahly + City FC)
    public static readonly Guid VendorProSportPartyId = new("aaaaaaaa-4444-4444-4444-aaaaaaaaaaaa");
    // 5. Parent of Omar Farouk
    public static readonly Guid ParentFaroukPartyId = new("aaaaaaaa-5555-5555-5555-aaaaaaaaaaaa");
    // 6. Tennis & Padel Pro (Falcon)
    public static readonly Guid CoachKarimPartyId = new("aaaaaaaa-6666-6666-6666-aaaaaaaaaaaa");

    // ── Well-Known Site IDs (OrganizationCore) ──
    public static readonly Guid AhlyMainSiteId = new("11111111-aaaa-aaaa-aaaa-111111111111");
    public static readonly Guid AhlyEastSiteId = new("11111111-bbbb-bbbb-bbbb-111111111111");
    public static readonly Guid CityMainSiteId = new("22222222-aaaa-aaaa-aaaa-222222222222");
    public static readonly Guid FalconMainSiteId = new("33333333-aaaa-aaaa-aaaa-333333333333");
    public static readonly Guid ApexMainSiteId = new("44444444-aaaa-aaaa-aaaa-444444444444");
    public static readonly Guid CommunityMainSiteId = new("55555555-aaaa-aaaa-aaaa-555555555555");

    // ── Well-Known Facility IDs (Venue) ──
    public static readonly Guid AhlyMainFacilityId = new("11111111-fa01-fa01-fa01-111111111111");
    public static readonly Guid AhlyTrainingFacilityId = new("11111111-fa02-fa02-fa02-111111111111");
    public static readonly Guid CityPitchFacilityId = new("22222222-fa01-fa01-fa01-222222222222");
    public static readonly Guid FalconRacquetFacilityId = new("33333333-fa01-fa01-fa01-333333333333");
    public static readonly Guid ApexAquaticsFacilityId = new("44444444-fa01-fa01-fa01-444444444444");
    public static readonly Guid CommunityHubFacilityId = new("55555555-fa01-fa01-fa01-555555555555");

    // ── Well-Known Catalog Items & PriceBooks (CatalogPricing) ──
    public static readonly Guid AhlyPitchCatalogItemId = new("11111111-ca01-ca01-ca01-111111111111");
    public static readonly Guid CityPitchCatalogItemId = new("22222222-ca01-ca01-ca01-222222222222");
    public static readonly Guid FalconPadelCatalogItemId = new("33333333-ca01-ca01-ca01-333333333333");
    public static readonly Guid ApexPoolCatalogItemId = new("44444444-ca01-ca01-ca01-444444444444");
    public static readonly Guid AhlyStandardPriceBookId = new("11111111-cb01-cb01-cb01-111111111111");
    public static readonly Guid CityStandardPriceBookId = new("22222222-cb01-cb01-cb01-222222222222");
    public static readonly Guid FalconStandardPriceBookId = new("33333333-cb01-cb01-cb01-333333333333");
    public static readonly Guid ApexStandardPriceBookId = new("44444444-cb01-cb01-cb01-444444444444");

    // ── Well-Known Staff IDs (Hrms) ──
    public static readonly Guid CoachTarekStaffId = new("aaaaaaaa-1111-f001-f001-aaaaaaaaaaaa");
    public static readonly Guid PhysioSarahStaffId = new("aaaaaaaa-2222-f002-f002-aaaaaaaaaaaa");
    public static readonly Guid CoachKarimStaffId = new("aaaaaaaa-6666-f006-f006-aaaaaaaaaaaa");

    // ── Well-Known Work Item IDs (WorkManagement) ──
    public static readonly Guid AhlyTurfWorkItemId = new("11111111-a001-a001-a001-111111111111");
    public static readonly Guid FalconPadelWorkItemId = new("33333333-a003-a003-a003-333333333333");
    public static readonly Guid ApexPoolWorkItemId = new("44444444-a004-a004-a004-444444444444");

    // ── Well-Known Marketplace IDs ──
    public static readonly Guid ScripeLabsDevProfileId = new("bbbbbbbb-1111-1111-1111-bbbbbbbbbbbb");
    public static readonly Guid PitchHeatmapAppId = new("bbbbbbbb-2222-2222-2222-bbbbbbbbbbbb");
    public static readonly Guid TacticsBoardAppId = new("bbbbbbbb-3333-3333-3333-bbbbbbbbbbbb");

    // ── Well-Known Media Folder IDs ──
    public static readonly Guid AhlyDocsFolderId = new("11111111-e0da-e0da-e0da-111111111111");
    public static readonly Guid FalconDocsFolderId = new("33333333-e0da-e0da-e0da-333333333333");
}
