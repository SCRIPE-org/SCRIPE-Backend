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
        CommunityTenantId,
    ];

    // ── Well-Known Platform Admin IDs ──
    public static readonly Guid PlatformSuperAdminId = new("baffe2a7-be94-443d-bb28-189914846962");
    public static readonly Guid PlatformOpsAdminId = new("60f88936-8bbd-4163-b437-85dd7d0d4afa");
    public static readonly Guid PlatformAuditorAdminId = new(
        "cbbef422-e80c-46dc-80fa-cbde55639abb"
    );
    public static readonly Guid PlatformSupportAdminId = new(
        "ec6c2acc-cb0a-4dae-8052-413ffffd4544"
    );
    public static readonly Guid PlatformSupportRoleId = new("64d21136-af02-42b6-a386-4f62674a775d");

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
    public static readonly Guid CommunityPendingAdminId = new(
        "59a18756-5c52-4c36-bc5b-6f189418eba0"
    );

    // ── Well-Known Enterprise Role Personas & Test Accounts (Segregation of Duties) ──
    // Al-Ahly SC (Enterprise Tenant)
    public static readonly Guid AhlyBookingCoordinatorAdminId = new(
        "b37728d8-63e3-40ec-a4a6-39b6e1cc6813"
    );
    public static readonly Guid AhlyBookingCoordinatorRoleId = new(
        "d628c460-6c0f-4767-88ef-a413e395d1fa"
    );
    public static readonly Guid AhlyFinanceOfficerAdminId = new(
        "04aa2fc9-e1c7-4d39-b051-326b4a11bfc9"
    );
    public static readonly Guid AhlyFinanceOfficerRoleId = new(
        "26b99cc4-6549-46d9-ab9d-ea0d20631bb9"
    );
    public static readonly Guid AhlyFrontDeskAdminId = new("f228e95f-e735-4b3a-8d14-5e302be98ff3");
    public static readonly Guid AhlyFrontDeskRoleId = new("47e92b7b-ef8a-4c05-8d7f-8135d9048e1f");
    public static readonly Guid AhlyHeadCoachAdminId = new("e1cbf047-d20a-41a0-89e1-286e1e00c92c");
    public static readonly Guid AhlyHeadCoachRoleId = new("487da1d5-a05f-4641-8e22-e1cfaa83754f");
    public static readonly Guid AhlyComplianceOfficerAdminId = new(
        "d875e3b9-ad96-4551-93f7-cb0a993982e2"
    );
    public static readonly Guid AhlyComplianceOfficerRoleId = new(
        "5eeec368-a966-41e3-a72f-42dd62599c77"
    );
    public static readonly Guid AhlyReadonlyAuditorAdminId = new(
        "01ed59df-0cde-46b6-8c08-7b8848c8592c"
    );
    public static readonly Guid AhlyReadonlyAuditorRoleId = new(
        "c688cefc-9326-4c2f-9b51-20fe2c96984f"
    );
    public static readonly Guid AhlyCrmManagerAdminId = new("7a110001-f40c-4df5-b1ba-760ce297b8d7");
    public static readonly Guid AhlyCrmManagerRoleId = new("7a110002-6c0f-4767-88ef-a413e395d1fa");
    public static readonly Guid AhlyCrmSalesRepAdminId = new(
        "7a220001-f40c-4df5-b1ba-760ce297b8d7"
    );
    public static readonly Guid AhlyCrmSalesRepRoleId = new("7a220002-6c0f-4767-88ef-a413e395d1fa");
    public static readonly Guid AhlySuspendedAdminId = new("23adaea6-a527-4951-b80f-9b831f1d35b4");

    // City Football Performance (Pro Academy Tenant)
    public static readonly Guid CityBookingCoordinatorAdminId = new(
        "05506892-4258-4223-a164-af08ca96686d"
    );
    public static readonly Guid CityBookingCoordinatorRoleId = new(
        "930f3667-00e3-4b68-a022-01a35468be22"
    );
    public static readonly Guid CityFinanceOfficerAdminId = new(
        "0fdcb113-4667-4989-8a9d-0150ca3da5d3"
    );
    public static readonly Guid CityFinanceOfficerRoleId = new(
        "fd1ec5f3-d09c-4729-a3df-1ba62fd98190"
    );
    public static readonly Guid CityHeadCoachAdminId = new("51927ff1-be0e-49cc-b245-a7ffc981b5e3");
    public static readonly Guid CityHeadCoachRoleId = new("38179276-ac49-4243-a74a-eeb6d881c9d3");
    public static readonly Guid CitySuspendedAdminId = new("b3b970a8-6421-4146-85f6-1bdc6d358334");

    // Desert Falcons Racquet Club (Ultra Tenant)
    public static readonly Guid FalconBookingCoordinatorAdminId = new(
        "6c8f884f-3c21-4221-9e9f-2c2c907735b7"
    );
    public static readonly Guid FalconBookingCoordinatorRoleId = new(
        "90b57bbb-764b-4471-bf5d-d57d91e1f1cf"
    );
    public static readonly Guid FalconFinanceOfficerAdminId = new(
        "e1f727c7-1618-4039-befc-d7ffd515e4ae"
    );
    public static readonly Guid FalconFinanceOfficerRoleId = new(
        "28e89778-9641-496c-9916-ea07f72b1fb1"
    );
    public static readonly Guid FalconFrontDeskAdminId = new(
        "ee76a345-52e6-48f6-b01e-8022cc7b0e54"
    );
    public static readonly Guid FalconFrontDeskRoleId = new("7117917f-dc29-4fa5-9aff-2502273bd925");
    public static readonly Guid FalconComplianceOfficerAdminId = new(
        "b49ea337-6306-4b5a-a2d5-c1d7a56d1e20"
    );
    public static readonly Guid FalconComplianceOfficerRoleId = new(
        "e1050f3f-6a5c-463e-9375-e809a0621363"
    );
    public static readonly Guid FalconSuspendedAdminId = new(
        "05ea1fa5-8d55-427b-bb71-b1772a3b138d"
    );

    // Apex Aquatics & Fitness (Pro Tenant)
    public static readonly Guid ApexBookingCoordinatorAdminId = new(
        "a18b657b-cce8-4f3f-bed7-0075c6dcd7b4"
    );
    public static readonly Guid ApexBookingCoordinatorRoleId = new(
        "5684a90f-6fe3-4273-a144-3d42c0f6fa34"
    );
    public static readonly Guid ApexFinanceOfficerAdminId = new(
        "4a5b4b1d-6614-4b6a-be23-315701c69a60"
    );
    public static readonly Guid ApexFinanceOfficerRoleId = new(
        "644a9394-f5d7-45ab-8b73-ea71b64a6533"
    );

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
    public static readonly Guid AhlyTrainingFacilityId = new(
        "501b6275-99a5-4641-9dc1-bdecc55263a9"
    );
    public static readonly Guid AhlyAquaticsFacilityId = new(
        "11223344-5566-4777-8899-aabbccddeeff"
    );
    public static readonly Guid AhlySquashFacilityId = new("22334455-6677-4888-99aa-bbccddeeff00");
    public static readonly Guid AhlyZayedPadelFacilityId = new(
        "33445566-7788-4999-aabb-ccddeeff0011"
    );
    public static readonly Guid CityPitchFacilityId = new("097c8a08-4275-450c-ac6a-95bc6218ae7b");
    public static readonly Guid CityIndoorDomeFacilityId = new(
        "44556677-8899-4aaa-bbcc-ddeeff001122"
    );
    public static readonly Guid FalconRacquetFacilityId = new(
        "b53198e6-147b-4269-91d4-45b1ad3dd584"
    );
    public static readonly Guid FalconTennisFacilityId = new(
        "55667788-99aa-4bbb-ccdd-eeff00112233"
    );
    public static readonly Guid ApexAquaticsFacilityId = new(
        "af676ba6-d673-4916-8eee-cdb0a47e16d0"
    );
    public static readonly Guid ApexHydroFacilityId = new("66778899-aabb-4ccc-ddee-ff0011223344");
    public static readonly Guid CommunityHubFacilityId = new(
        "d8b344a1-2592-43fb-b065-16f541169995"
    );
    public static readonly Guid CommunityFiveASideFacilityId = new(
        "778899aa-bbcc-4ddd-eeff-001122334455"
    );

    // ── Well-Known Schedulable Resource / Court IDs (Venue) ──
    public static readonly Guid AhlyCourt1Id = new("5baea5a8-5e69-4219-b8b0-b9f1aa311b97"); // Pitch 1 (11v11 FIFA Grade)
    public static readonly Guid AhlyCourt2Id = new("05a52076-e361-4bc1-a154-fe3180e5b704"); // Athletics 400m Track
    public static readonly Guid AhlyPitchTrainBId = new("4ba125fd-0a4b-4ac4-a535-61ba7a4750dc");
    public static readonly Guid AhlyPitch5aSideId = new("10ef1bf1-3ea9-4327-aed8-9c350cf43d92");
    public static readonly Guid AhlyOlympicPoolId = new("5d4b629d-ab8b-46a3-aedd-1699abfcc87b");
    public static readonly Guid AhlySquashShowcourtId = new("35eec8df-1667-43c4-b4ad-d6396ec648ff");
    public static readonly Guid AhlySquashCourt1Id = new("542d2f5c-545b-45d4-b2c5-7c76373933f3");
    public static readonly Guid AhlyBasketballArenaId = new("3921e047-5c46-447a-b2e5-2c6df5a0fa1d");
    public static readonly Guid AhlyVolleyballHallId = new("3dd69dc2-b6a5-4288-8841-9f244c97b889");
    public static readonly Guid AhlyConditioningGymId = new("f0296326-91dc-4eb9-9fb8-f07510a2931b");
    public static readonly Guid AhlyZayedPadel1Id = new("16bbe01c-5d55-4cca-8678-7669f0b02b31");
    public static readonly Guid AhlyZayedPadel2Id = new("788a9953-3734-4a85-9a30-034eec9133f7");
    public static readonly Guid AhlyZayedPitch7aSideId = new(
        "a493fd5e-e456-4ffd-83c5-c23b3a4c8f76"
    );
    public static readonly Guid AhlyBadmintonArenaId = new("6c39a90c-38ca-40de-94e8-109f2084dad5");
    public static readonly Guid AhlyTableTennisArenaId = new(
        "593e5d70-be4e-424a-8e95-beea42dcbcc9"
    );
    public static readonly Guid AhlyHandballHallId = new("6c41bd2e-81a2-4c4f-a363-4325fdf75351");
    public static readonly Guid AhlyMartialArtsDojoId = new("0e941343-c1cb-480c-b846-2654ca58f4d7");

    public static readonly IReadOnlyList<Guid> AllAhlyCourtIds =
    [
        AhlyCourt1Id,
        AhlyCourt2Id,
        AhlyPitchTrainBId,
        AhlyPitch5aSideId,
        AhlyOlympicPoolId,
        AhlySquashShowcourtId,
        AhlySquashCourt1Id,
        AhlyBasketballArenaId,
        AhlyVolleyballHallId,
        AhlyConditioningGymId,
        AhlyZayedPadel1Id,
        AhlyZayedPadel2Id,
        AhlyZayedPitch7aSideId,
        AhlyBadmintonArenaId,
        AhlyTableTennisArenaId,
        AhlyHandballHallId,
        AhlyMartialArtsDojoId,
    ];

    // ── Well-Known Catalog Items & PriceBooks (CatalogPricing) ──
    public static readonly Guid AhlyPitchCatalogItemId = new(
        "01c35cd7-f3e6-470c-967c-77cb5f2ff72b"
    );
    public static readonly Guid CityPitchCatalogItemId = new(
        "dc9f623d-edaa-4bfd-9aae-f2069ae08112"
    );
    public static readonly Guid FalconPadelCatalogItemId = new(
        "9d5db38b-5387-452a-91fc-8fba1e6adde6"
    );
    public static readonly Guid ApexPoolCatalogItemId = new("b2cfc1ac-8e24-4fd3-b330-1d04f14f10ce");
    public static readonly Guid AhlyStandardPriceBookId = new(
        "03274d44-02a9-4798-af99-feada1f59f72"
    );
    public static readonly Guid CityStandardPriceBookId = new(
        "aea9477e-7574-45b7-9a74-fa5efa2674af"
    );
    public static readonly Guid FalconStandardPriceBookId = new(
        "ee48bdb2-45b2-462c-abcb-bf41c05cdbb8"
    );
    public static readonly Guid ApexStandardPriceBookId = new(
        "a40b88de-c8fb-4b00-889e-3896292ffe68"
    );

    // ── Well-Known Staff IDs (Hrms) ──
    public static readonly Guid CoachTarekStaffId = new("8cf646ad-eb46-42ec-bcfb-ff6119f96cf0");
    public static readonly Guid PhysioSarahStaffId = new("753d86d6-0096-4b00-9e36-ee9a3c45c1a7");
    public static readonly Guid CoachKarimStaffId = new("d18f1388-f1f5-4eca-b7bf-5d4f8ad52188");

    // ── Well-Known Work Item IDs (WorkManagement) ──
    public static readonly Guid AhlyTurfWorkItemId = new("0ce69c42-aefe-4334-8b93-812132a9a974");
    public static readonly Guid FalconPadelWorkItemId = new("9a28c376-2f4a-4097-8dfd-1387d121f38d");
    public static readonly Guid ApexPoolWorkItemId = new("07add4d9-2172-471e-b1a8-91d2be3b22f9");

    // ── Well-Known Marketplace IDs ──
    public static readonly Guid ScripeLabsDevProfileId = new(
        "fa279188-da66-4ded-bb2d-fc1f1fd3f39d"
    );
    public static readonly Guid PitchHeatmapAppId = new("2be460dc-463f-4dfc-b931-3b3c494a717a");
    public static readonly Guid TacticsBoardAppId = new("6470df81-9c7a-46ee-9298-26bfb6d14f4c");

    // ── Well-Known Media Folder IDs ──
    public static readonly Guid AhlyDocsFolderId = new("06dcb06e-655d-4f3f-a3f5-3f13a14194dd");
    public static readonly Guid FalconDocsFolderId = new("309025ee-505d-4d83-b6f3-ff9c1092e0be");

    /// <summary>
    /// Generates a reproducible, collision-free UUID v4-conforming deterministic identifier
    /// scoped by tenant/namespace, entity type tag, and integer index.
    /// Enables zero-leakage cross-module references across Identity, Contacts, Venue, and Finance.
    /// </summary>
    public static Guid CreateDeterministicGuid(Guid scopeId, string entityType, int index)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        var raw = System.Text.Encoding.UTF8.GetBytes($"{scopeId:N}:{entityType}:{index}");
        var hash = md5.ComputeHash(raw);
        // RFC 4122 compliance: set version to 4 (0100) and variant to RFC (10)
        hash[6] = (byte)((hash[6] & 0x0F) | 0x40);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash);
    }
}
