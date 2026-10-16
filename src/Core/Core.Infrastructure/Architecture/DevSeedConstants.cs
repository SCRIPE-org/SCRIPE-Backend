namespace Core.Infrastructure.Architecture;

/// <summary>
/// Deterministic well-known identifiers and settings for development/test seeding.
/// Authentic, realistic UUID v4 values enabling cross-module data linkage
/// (Identity Tenants <-> Entitlements Subscriptions <-> Venue Facilities <-> Party Contacts)
/// without artificial repetitive hex patterns.
/// </summary>
public static class DevSeedConstants
{
    // ── Standard Default Password ──
    public const string DefaultPassword = "P@ssw0rd";

    // ── Well-Known Tenant IDs (Authentic UUID v4) ──
    public static readonly Guid AhlyTenantId = new("944caec0-f3fd-454c-878a-da833a3c7c6c");
    public static readonly Guid CityTenantId = new("2b59128b-1205-4381-95a6-345bf3453e0b");
    public static readonly Guid FalconTenantId = new("1f4d4c15-076b-48f2-be34-de96868bddfc");
    public static readonly Guid ApexTenantId = new("7633dc6d-66d7-433b-ad6b-62a3c375a31c");
    public static readonly Guid CommunityTenantId = new("7f79f6b4-9395-48b4-9cb2-227dca68761e");

    public static readonly IReadOnlyList<Guid> AllTenantIds =
    [
        AhlyTenantId,
        CityTenantId,
        FalconTenantId,
        ApexTenantId,
        CommunityTenantId
    ];

    // ── Well-Known Platform Admin IDs ──
    public static readonly Guid PlatformSuperAdminId = new("baffe2a7-be94-443d-bb28-189914846962");
    public static readonly Guid PlatformOpsAdminId = new("60f88936-8bbd-4163-b437-85dd7d0d4afa");
    public static readonly Guid PlatformAuditorAdminId = new("cbbef422-e80c-46dc-80fa-cbde55639abb");

    // ── Well-Known Tenant Admin IDs (Activated & Pending/Unactivated) ──
    public static readonly Guid AhlySuperAdminId = new("1ac0aade-f40c-4df5-b1ba-760ce297b8d7");
    public static readonly Guid AhlyPendingAdminId = new("e60f9713-916e-44fc-9586-3f3cdac87b73");
    public static readonly Guid CitySuperAdminId = new("c057912d-23a2-4c25-9baf-42fad4a6f60b");
    public static readonly Guid CityPendingAdminId = new("2ab384dd-f9af-4592-bf50-2c385a4adecd");
    public static readonly Guid FalconSuperAdminId = new("8d128105-d367-4f67-9605-813d575f319c");
    public static readonly Guid FalconPendingAdminId = new("6ad64726-6f6c-464d-8827-495e5fe3125a");
    public static readonly Guid ApexSuperAdminId = new("c51af84d-2085-473c-a9c7-bb50f4b1f252");
    public static readonly Guid ApexPendingAdminId = new("ae425f9c-c946-46e4-8cea-de7dfc51696f");
    public static readonly Guid CommunitySuperAdminId = new("428d7395-ca81-47c0-b89f-a90e6c2ea753");
    public static readonly Guid CommunityPendingAdminId = new("59a18756-5c52-4c36-bc5b-6f189418eba0");

    // ── Well-Known Cross-Tenant Shared Contact / Party IDs ──
    // 1. Head Coach (Ahly + City FC)
    public static readonly Guid CoachTarekPartyId = new("78872cff-8984-418b-ba43-942e191b207b");
    // 2. Sports Medicine & Physio Specialist (Falcon + Apex)
    public static readonly Guid PhysioSarahPartyId = new("92523b9e-7574-4e03-b458-543a4d9d8451");
    // 3. Multi-club Youth Athlete (Ahly + Falcon)
    public static readonly Guid AthleteOmarPartyId = new("5ee44dc2-f445-47f8-b75e-d1f7aa52006f");
    // 4. Equipment & Apparel Vendor Organization (Ahly + City FC)
    public static readonly Guid VendorProSportPartyId = new("055c95af-f7ce-4fc9-8bd3-483d2c3ba141");
    // 5. Parent of Omar Farouk
    public static readonly Guid ParentFaroukPartyId = new("f32f5610-c672-4cc1-b78c-d8d62fddc945");
    // 6. Tennis & Padel Pro (Falcon)
    public static readonly Guid CoachKarimPartyId = new("85aae206-f7f6-43d8-9f5e-14ec82f477ec");
    // 7. Duplicate Candidate for Merge Testing (Ahly)
    public static readonly Guid DuplicateOmarPartyId = new("3e7c8519-72f8-45a1-9430-80ea5d1ce32b");

    // ── Well-Known Site IDs (OrganizationCore) ──
    public static readonly Guid AhlyMainSiteId = new("a98f7401-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyEastSiteId = new("ba17bfb3-d042-476f-9ba3-5e648f81b903");
    public static readonly Guid CityMainSiteId = new("95aa8779-63fa-486d-b900-1b4625c2f66d");
    public static readonly Guid FalconMainSiteId = new("9785bd74-a36b-47b4-b780-41fff6874c05");
    public static readonly Guid ApexMainSiteId = new("764ec864-0851-4a1d-9f9c-0e12d447ee03");
    public static readonly Guid CommunityMainSiteId = new("318a7238-a543-4109-ab1e-b6d8be64d78b");

    // ── Well-Known Facility IDs (Venue) ──
    public static readonly Guid AhlyMainFacilityId = new("bcb46a38-e3a6-4e30-971f-44cf9485dc67");
    public static readonly Guid AhlyTrainingFacilityId = new("501b6275-99a5-4641-9dc1-bdecc55263a9");
    public static readonly Guid CityPitchFacilityId = new("097c8a08-4275-450c-ac6a-95bc6218ae7b");
    public static readonly Guid FalconRacquetFacilityId = new("b53198e6-147b-4269-91d4-45b1ad3dd584");
    public static readonly Guid ApexAquaticsFacilityId = new("af676ba6-d673-4916-8eee-cdb0a47e16d0");
    public static readonly Guid CommunityHubFacilityId = new("d8b344a1-2592-43fb-b065-16f541169995");

    // ── Well-Known Catalog Items & PriceBooks (CatalogPricing) ──
    public static readonly Guid AhlyPitchCatalogItemId = new("01c35cd7-f3e6-470c-967c-77cb5f2ff72b");
    public static readonly Guid CityPitchCatalogItemId = new("dc9f623d-edaa-4bfd-9aae-f2069ae08112");
    public static readonly Guid FalconPadelCatalogItemId = new("9d5db38b-5387-452a-91fc-8fba1e6adde6");
    public static readonly Guid ApexPoolCatalogItemId = new("b2cfc1ac-8e24-4fd3-b330-1d04f14f10ce");
    public static readonly Guid AhlyStandardPriceBookId = new("03274d44-02a9-4798-af99-feada1f59f72");
    public static readonly Guid CityStandardPriceBookId = new("aea9477e-7574-45b7-9a74-fa5efa2674af");
    public static readonly Guid FalconStandardPriceBookId = new("ee48bdb2-45b2-462c-abcb-bf41c05cdbb8");
    public static readonly Guid ApexStandardPriceBookId = new("a40b88de-c8fb-4b00-889e-3896292ffe68");

    // ── Well-Known Staff IDs (Hrms) ──
    public static readonly Guid CoachTarekStaffId = new("8cf646ad-eb46-42ec-bcfb-ff6119f96cf0");
    public static readonly Guid PhysioSarahStaffId = new("753d86d6-0096-4b00-9e36-ee9a3c45c1a7");
    public static readonly Guid CoachKarimStaffId = new("d18f1388-f1f5-4eca-b7bf-5d4f8ad52188");

    // ── Well-Known Work Item IDs (WorkManagement) ──
    public static readonly Guid AhlyTurfWorkItemId = new("0ce69c42-aefe-4334-8b93-812132a9a974");
    public static readonly Guid FalconPadelWorkItemId = new("9a28c376-2f4a-4097-8dfd-1387d121f38d");
    public static readonly Guid ApexPoolWorkItemId = new("07add4d9-2172-471e-b1a8-91d2be3b22f9");

    // ── Well-Known Marketplace IDs ──
    public static readonly Guid ScripeLabsDevProfileId = new("fa279188-da66-4ded-bb2d-fc1f1fd3f39d");
    public static readonly Guid PitchHeatmapAppId = new("2be460dc-463f-4dfc-b931-3b3c494a717a");
    public static readonly Guid TacticsBoardAppId = new("6470df81-9c7a-46ee-9298-26bfb6d14f4c");

    // ── Well-Known Media Folder IDs ──
    public static readonly Guid AhlyDocsFolderId = new("06dcb06e-655d-4f3f-a3f5-3f13a14194dd");
    public static readonly Guid FalconDocsFolderId = new("309025ee-505d-4d83-b6f3-ff9c1092e0be");
}
