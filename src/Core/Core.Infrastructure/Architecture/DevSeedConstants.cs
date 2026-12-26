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

    // ── SCRIPE Internal Dogfooding Demo Identifiers (Scoped by Live TenantId) ──
    /// <summary>Derives the OrganizationCore site identifier for SCRIPE Cairo HQ and Demo Arena.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoSiteId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoSite", 1);

    /// <summary>Derives the Venue facility identifier for the SCRIPE Demo Arena showcase complex.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoArenaFacilityId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoArenaFacility", 1);

    /// <summary>Derives the Venue schedulable resource identifier for the SCRIPE showcase football pitch.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoPitchResourceId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoPitchResource", 1);

    /// <summary>Derives the Venue schedulable resource identifier for the SCRIPE showcase panoramic padel court.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoPadelResourceId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoPadelResource", 1);

    /// <summary>Derives the Identity admin identifier for the SCRIPE internal CRM commercial manager.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeCrmManagerAdminId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeCrmManagerAdmin", 1);

    /// <summary>Derives the Identity role identifier for the SCRIPE internal CRM commercial manager role.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeCrmManagerRoleId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeCrmManagerRole", 1);

    /// <summary>Derives the Identity admin identifier for the SCRIPE internal enterprise account executive.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeCrmSalesRepAdminId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeCrmSalesRepAdmin", 1);

    /// <summary>Derives the Identity role identifier for the SCRIPE internal CRM sales representative role.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeCrmSalesRepRoleId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeCrmSalesRepRole", 1);

    /// <summary>Derives the Identity admin identifier for the SCRIPE internal demo arena coordinator.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeVenueOpsAdminId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeVenueOpsAdmin", 1);

    /// <summary>Derives the Identity role identifier for the SCRIPE internal demo arena coordinator role.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeVenueOpsRoleId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeVenueOpsRole", 1);

    /// <summary>Derives the PartyKernel organization party identifier for Nile Sporting Ventures SAE in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoClubOrgContactId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoClubOrgParty", 1);

    /// <summary>Derives the PartyKernel organization party identifier for the Egyptian Federation of Padel in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoFederationOrgContactId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoFederationOrgParty", 1);

    /// <summary>Derives the PartyKernel person party identifier for the primary SCRIPE B2B stakeholder contact.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoDirectorPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoDirectorParty", 1);

    /// <summary>Derives the PartyKernel person party identifier for the federation operations contact in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoOpsLeadPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoOpsLeadParty", 1);

    /// <summary>Derives the PartyKernel person party identifier for the showcase coach booking SCRIPE Demo Arena slots.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoCoachPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoCoachParty", 1);

    /// <summary>Derives the PartyKernel organization party identifier for Pyramids Sports Academy in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoAcademyOrgPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoAcademyOrgParty", 1);

    /// <summary>Derives the PartyKernel organization party identifier for Red Sea Resorts and Hospitality in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoResortOrgPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoResortOrgParty", 1);

    /// <summary>Derives the PartyKernel organization party identifier for Gezira Heritage Sporting Club in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoHeritageClubOrgPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoHeritageClubOrgParty", 1);

    /// <summary>Derives the PartyKernel organization party identifier for Delta Regional Gym Franchise in SCRIPE CRM.</summary>
    /// <param name="scripeTenantId">Runtime identifier of the <c>SCRIPE</c> internal tenant.</param>
    /// <returns>An RFC 4122 UUID v4 derived deterministically from <paramref name="scripeTenantId"/>.</returns>
    public static Guid GetScripeDemoDeltaGymOrgPartyId(Guid scripeTenantId) =>
        CreateDeterministicGuid(scripeTenantId, "ScripeDemoDeltaGymOrgParty", 1);

    // ── Well-Known Tenant IDs (Authentic UUID v4) ──
    public static readonly Guid AhlyTenantId = new("944caec0-f3fd-454c-878a-da833a3c7c6c");
    public static readonly Guid CityTenantId = new("2b59128b-1205-4381-95a6-345bf3453e0b");
    public static readonly Guid FalconTenantId = new("1f4d4c15-076b-48f2-be34-de96868bddfc");
    public static readonly Guid ApexTenantId = new("7633dc6d-66d7-433b-ad6b-62a3c375a31c");
    public static readonly Guid CommunityTenantId = new("7f79f6b4-9395-48b4-9cb2-227dca68761e");
    public static readonly Guid ArabContractorsTenantId = new(
        "8b4f2c91-6e1a-4d3b-9c7e-2a5f8b1d4e60"
    );

    public static readonly IReadOnlyList<Guid> AllTenantIds =
    [
        AhlyTenantId,
        CityTenantId,
        FalconTenantId,
        ApexTenantId,
        CommunityTenantId,
        ArabContractorsTenantId,
    ];

    // ── Well-Known Platform Admin IDs ──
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
    public static readonly Guid ArabContractorsSuperAdminId = new(
        "1d7a4e82-9c3b-4f10-a5d2-7e8b3c1f9a04"
    );
    public static readonly Guid ArabContractorsPendingAdminId = new(
        "2e8b5f93-0d4c-4a21-b6e3-8f9c4d2a0b15"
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
    public static readonly Guid AhlyHrMgrAdminId = new("8b110001-f40c-4df5-b1ba-760ce297b8d7");
    public static readonly Guid AhlyHrMgrRoleId = new("8b110002-6c0f-4767-88ef-a413e395d1fa");
    public static readonly Guid AhlyBranchMgrAdminId = new("8b220001-f40c-4df5-b1ba-760ce297b8d7");
    public static readonly Guid AhlyBranchMgrRoleId = new("8b220002-6c0f-4767-88ef-a413e395d1fa");
    public static readonly Guid AhlyHrAuditorAdminId = new("8b330001-f40c-4df5-b1ba-760ce297b8d7");
    public static readonly Guid AhlyHrAuditorRoleId = new("8b330002-6c0f-4767-88ef-a413e395d1fa");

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

    // Arab Contractors FC (نادي المقاولون العرب - Enterprise Tenant)
    public static readonly Guid ArabContractorsBookingCoordinatorAdminId = new(
        "3f9c6a04-1e5d-4b32-87f4-9a0d5e3b1c26"
    );
    public static readonly Guid ArabContractorsBookingCoordinatorRoleId = new(
        "4a0d7b15-2f6e-4c43-98a5-0b1e6f4c2d37"
    );
    public static readonly Guid ArabContractorsFinanceOfficerAdminId = new(
        "5b1e8c26-3a7f-4d54-a9b6-1c2f7a5d3e48"
    );
    public static readonly Guid ArabContractorsFinanceOfficerRoleId = new(
        "6c2f9d37-4b80-4e65-bac7-2d3a8b6e4f59"
    );
    public static readonly Guid ArabContractorsFrontDeskAdminId = new(
        "7d3a0e48-5c91-4f76-8bd8-3e4b9c7f5a60"
    );
    public static readonly Guid ArabContractorsFrontDeskRoleId = new(
        "8e4b1f59-6d02-4a87-9ce9-4f5c0d8a6b71"
    );
    public static readonly Guid ArabContractorsHeadCoachAdminId = new(
        "9f5c2a60-7e13-4b98-adf0-5a6d1e9b7c82"
    );
    public static readonly Guid ArabContractorsHeadCoachRoleId = new(
        "0a6d3b71-8f24-4ca9-be01-6b7e2f0c8d93"
    );
    public static readonly Guid ArabContractorsComplianceOfficerAdminId = new(
        "3d9a6e04-1c57-4fdc-a134-9e0b5c3f1a26"
    );
    public static readonly Guid ArabContractorsComplianceOfficerRoleId = new(
        "4e0b7f15-2d68-40ed-b245-0f1c6d4a2b37"
    );
    public static readonly Guid ArabContractorsCrmManagerAdminId = new(
        "1b7e4c82-9a35-4dba-8f12-7c8f3a1d9e04"
    );
    public static readonly Guid ArabContractorsCrmManagerRoleId = new(
        "2c8f5d93-0b46-4ecb-9023-8d9a4b2e0f15"
    );
    public static readonly Guid ArabContractorsCrmSalesRepAdminId = new(
        "6a3e9b17-4f80-42cf-a156-2b4e9d6c0f83"
    );
    public static readonly Guid ArabContractorsCrmSalesRepRoleId = new(
        "7b4f0c28-5a91-43d0-b267-3c5f0e7d1a94"
    );
    public static readonly Guid ArabContractorsSuspendedAdminId = new(
        "5f1c8a26-3e79-41fe-8356-1a2d7e5b3c48"
    );

    // ── Well-Known Cross-Tenant Shared Contact / Party IDs ──
    // 1. Head Coach (Ahly + City FC)
    public static readonly Guid CoachTarekContactId = new("78872cff-8984-418b-ba43-942e191b207b");

    // 2. Sports Medicine & Physio Specialist (Falcon + Apex)
    public static readonly Guid PhysioSarahContactId = new("92523b9e-7574-4e03-b458-543a4d9d8451");

    // 3. Multi-club Youth Athlete (Ahly + Falcon)
    public static readonly Guid AthleteOmarContactId = new("5ee44dc2-f445-47f8-b75e-d1f7aa52006f");

    // 4. Equipment & Apparel Vendor Organization (Ahly + City FC)
    public static readonly Guid VendorProSportPartyId = new("055c95af-f7ce-4fc9-8bd3-483d2c3ba141");

    // 5. Parent of Omar Farouk
    public static readonly Guid ParentFaroukContactId = new("f32f5610-c672-4cc1-b78c-d8d62fddc945");

    // 6. Tennis & Padel Pro (Falcon)
    public static readonly Guid CoachKarimPartyId = new("85aae206-f7f6-43d8-9f5e-14ec82f477ec");

    // 7. Duplicate Candidate for Merge Testing (Ahly)
    public static readonly Guid DuplicateOmarPartyId = new("3e7c8519-72f8-45a1-9430-80ea5d1ce32b");

    // 8. Arab Contractors FC Flagship Coaching Staff & Key Contacts
    public static readonly Guid AcfcCoachAhmedHassanPartyId = new(
        "8c5a1d39-6b02-44e1-8378-4d6a1f8e2b05"
    );
    public static readonly Guid AcfcCoachOmarPartyId = new("9d6b2e40-7c13-45f2-9489-5e7b2a9f3c16");
    public static readonly Guid AcfcCoachKarimPartyId = new("0e7c3f51-8d24-4603-a59a-6f8c3b0a4d27");
    public static readonly Guid AcfcCoachTarekPartyId = new("1f8d4a62-9e35-4714-b6ab-7a9d4c1b5e38");

    // ── Well-Known Branch & Department IDs (OrganizationCore / HRMS Shared Keys) ──
    public static readonly Guid AhlyMainBranchId = new("a1000001-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyEastBranchId = new("a1000002-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyCoachingDeptId = new("d1000001-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyYouthCoachingDeptId = new(
        "d1000002-75ef-42b2-8368-ea831c228b46"
    );
    public static readonly Guid AhlyMedicalDeptId = new("d1000003-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyFinanceDeptId = new("d1000004-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyOpsDeptId = new("d1000005-75ef-42b2-8368-ea831c228b46");

    // ── Well-Known Site IDs (OrganizationCore) ──
    public static readonly Guid AhlyMainSiteId = new("a98f7401-75ef-42b2-8368-ea831c228b46");
    public static readonly Guid AhlyEastSiteId = new("ba17bfb3-d042-476f-9ba3-5e648f81b903");
    public static readonly Guid CityMainSiteId = new("95aa8779-63fa-486d-b900-1b4625c2f66d");
    public static readonly Guid FalconMainSiteId = new("9785bd74-a36b-47b4-b780-41fff6874c05");
    public static readonly Guid ApexMainSiteId = new("764ec864-0851-4a1d-9f9c-0e12d447ee03");
    public static readonly Guid CommunityMainSiteId = new("318a7238-a543-4109-ab1e-b6d8be64d78b");
    public static readonly Guid ArabContractorsMainSiteId = new(
        "6a2d9b37-4f80-420f-9467-2b3e8f6c4d59"
    );
    public static readonly Guid ArabContractorsEastSiteId = new(
        "7b3e0c48-5a91-4310-a578-3c4f9a7d5e60"
    );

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
    public static readonly Guid ArabContractorsStadiumFacilityId = new(
        "8c4f1d59-6b02-4421-b689-4d5a0b8e6f71"
    );
    public static readonly Guid ArabContractorsTrainingFacilityId = new(
        "9d5a2e60-7c13-4532-879a-5e6b1c9f7a82"
    );
    public static readonly Guid ArabContractorsAquaticsFacilityId = new(
        "0e6b3f71-8d24-4643-98ab-6f7c2d0a8b93"
    );
    public static readonly Guid ArabContractorsPadelFacilityId = new(
        "1f7c4a82-9e35-4754-a9bc-7a8d3e1b9c04"
    );
    public static readonly Guid ArabContractorsFitnessFacilityId = new(
        "2a8d5b93-0f46-4865-bacd-8b9e4f2c0d15"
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

    // Arab Contractors FC Schedulable Resource / Court IDs
    public static readonly Guid ArabContractorsPitch11v11Id = new(
        "3b9e6c04-1a57-4976-8cde-9c0f5a3d1e26"
    );
    public static readonly Guid ArabContractorsPitch7v7Id = new(
        "4c0f7d15-2b68-4a87-9def-0d1a6b4e2f37"
    );
    public static readonly Guid ArabContractorsPitch5v5Id = new(
        "5d1a8e26-3c79-4b98-aef0-1e2b7c5f3a48"
    );
    public static readonly Guid ArabContractorsPadelCourt1Id = new(
        "6e2b9f37-4d8a-4ca9-bf01-2f3c8d6a4b59"
    );
    public static readonly Guid ArabContractorsPadelCourt2Id = new(
        "7f3c0a48-5e9b-4dba-8012-3a4d9e7b5c60"
    );
    public static readonly Guid ArabContractorsOlympicPoolId = new(
        "8a4d1b59-6f0c-4ecb-9123-4b5e0f8c6d71"
    );
    public static readonly Guid ArabContractorsConditioningGymId = new(
        "9b5e2c60-7a1d-4fdc-a234-5c6f1a9d7e82"
    );

    public static readonly IReadOnlyList<Guid> AllArabContractorsCourtIds =
    [
        ArabContractorsPitch11v11Id,
        ArabContractorsPitch7v7Id,
        ArabContractorsPitch5v5Id,
        ArabContractorsPadelCourt1Id,
        ArabContractorsPadelCourt2Id,
        ArabContractorsOlympicPoolId,
        ArabContractorsConditioningGymId,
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
    public static readonly Guid ArabContractorsPitchCatalogItemId = new(
        "0c6f3d71-8b2e-40ed-b345-6d7a2b0e8f93"
    );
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
    public static readonly Guid ArabContractorsStandardPriceBookId = new(
        "1d7a4e82-9c3f-41fe-8456-7e8b3c1f9a05"
    );

    // ── Well-Known Staff IDs (Hrms) ──
    public static readonly Guid CoachTarekStaffId = new("8cf646ad-eb46-42ec-bcfb-ff6119f96cf0");
    public static readonly Guid PhysioSarahStaffId = new("753d86d6-0096-4b00-9e36-ee9a3c45c1a7");
    public static readonly Guid CoachKarimStaffId = new("d18f1388-f1f5-4eca-b7bf-5d4f8ad52188");
    public static readonly Guid CoachAhmedHassanStaffId = new(
        "2e8b5f93-0d4a-420f-9567-8f9c4d2a0b16"
    );
    public static readonly Guid CoachOmarStaffId = new("3f9c6a04-1e5b-4310-a678-9a0d5e3b1c27");
    public static readonly Guid CoachKarimAcfcStaffId = new("4a0d7b15-2f6c-4421-b789-0b1e6f4c2d38");
    public static readonly Guid CoachTarekAcfcStaffId = new("5b1e8c26-3a7d-4532-889a-1c2f7a5d3e49");

    // ── Well-Known Work Item IDs (WorkManagement) ──
    public static readonly Guid AhlyTurfWorkItemId = new("0ce69c42-aefe-4334-8b93-812132a9a974");
    public static readonly Guid FalconPadelWorkItemId = new("9a28c376-2f4a-4097-8dfd-1387d121f38d");
    public static readonly Guid ApexPoolWorkItemId = new("07add4d9-2172-471e-b1a8-91d2be3b22f9");
    public static readonly Guid ArabContractorsTurfWorkItemId = new(
        "6c2f9d37-4b8e-4643-99ab-2d3a8b6e4f50"
    );

    // ── Well-Known Marketplace IDs ──
    public static readonly Guid ScripeLabsDevProfileId = new(
        "fa279188-da66-4ded-bb2d-fc1f1fd3f39d"
    );
    public static readonly Guid PitchHeatmapAppId = new("2be460dc-463f-4dfc-b931-3b3c494a717a");
    public static readonly Guid TacticsBoardAppId = new("6470df81-9c7a-46ee-9298-26bfb6d14f4c");

    // ── Well-Known Media Folder IDs ──
    public static readonly Guid AhlyDocsFolderId = new("06dcb06e-655d-4f3f-a3f5-3f13a14194dd");
    public static readonly Guid FalconDocsFolderId = new("309025ee-505d-4d83-b6f3-ff9c1092e0be");
    public static readonly Guid ArabContractorsDocsFolderId = new(
        "7d3a0e48-5c9f-4754-aabc-3e4b9c7f5a61"
    );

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
