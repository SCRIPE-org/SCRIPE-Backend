using Core.Infrastructure.Architecture;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deterministic SCRIPE internal staff account and multi-role verification persona catalog
/// under <see cref="IdentityDevDataSeeder"/> (zero hardcoded secrets).
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record ScripeInternalStaffAccountSpec(
        Guid AdminId,
        string Username,
        string Email,
        string FirstName,
        string LastName,
        string PhoneNumber,
        string StaffCode,
        IReadOnlyList<string> RoleCodes,
        IReadOnlyList<string> GroupCodes
    );

    private static IReadOnlyList<ScripeInternalStaffAccountSpec> GetScripeInternalStaffSpecs(
        Guid scripeTenantId
    ) =>
        [
            Staff(
                scripeTenantId,
                "scripe_exec_lead",
                "exec.lead@scripe-dev.local",
                "Hossam",
                "El-Shafei",
                "+201000000100",
                "#SCR-EXC-001",
                ["T_SCRIPE_EXEC_LEAD"],
                ["GRP_SCRIPE_EXEC"]
            ),
            Staff(
                scripeTenantId,
                "scripe_it_security",
                "it.security@scripe-dev.local",
                "Tarek",
                "Abdelrahman",
                "+201000000104",
                "#SCR-SEC-002",
                ["T_SCRIPE_IT_SEC"],
                ["GRP_SCRIPE_IT_SEC"]
            ),
            Staff(
                scripeTenantId,
                "scripe_dpo",
                "dpo.compliance@scripe-dev.local",
                "Yasmine",
                "Mansour",
                "+201000000105",
                "#SCR-CMP-003",
                ["T_SCRIPE_COMPLIANCE_DPO"],
                ["GRP_SCRIPE_COMPLIANCE"]
            ),
            Staff(
                scripeTenantId,
                "scripe_data_lead",
                "data.lead@scripe-dev.local",
                "Amr",
                "Abdelaziz",
                "+201000000106",
                "#SCR-DAT-004",
                ["T_SCRIPE_DATA_INT"],
                ["GRP_SCRIPE_DATA_INT"]
            ),
            new(
                DevSeedConstants.GetScripeCrmManagerAdminId(scripeTenantId),
                "scripe_crm_manager",
                "sales.director@scripe-dev.local",
                "Karim",
                "El-Naggar",
                "+201000000101",
                "#SCR-REV-002",
                ["T_SCRIPE_CRM_MANAGER"],
                ["GRP_SCRIPE_SALES"]
            ),
            Staff(
                scripeTenantId,
                "scripe_fin_controller",
                "finance.controller@scripe-dev.local",
                "Rania",
                "El-Masry",
                "+201000000107",
                "#SCR-FIN-005",
                ["T_SCRIPE_FIN_CTRL"],
                ["GRP_SCRIPE_FINANCE"]
            ),
            Staff(
                scripeTenantId,
                "scripe_hr_manager",
                "hr.manager@scripe-dev.local",
                "Dina",
                "Soliman",
                "+201000000108",
                "#SCR-HRM-006",
                ["T_SCRIPE_HR_MGR"],
                ["GRP_SCRIPE_HR"]
            ),
            new(
                DevSeedConstants.GetScripeVenueOpsAdminId(scripeTenantId),
                "scripe_venue_ops",
                "demo.ops@scripe-dev.local",
                "Mostafa",
                "Hamed",
                "+201000000103",
                "#SCR-OPS-004",
                ["T_SCRIPE_VENUE_OPS"],
                ["GRP_SCRIPE_DEMO"]
            ),
            new(
                DevSeedConstants.GetScripeCrmSalesRepAdminId(scripeTenantId),
                "scripe_crm_rep",
                "account.exec@scripe-dev.local",
                "Nourhan",
                "Zaki",
                "+201000000102",
                "#SCR-REV-003",
                ["T_SCRIPE_CRM_SALES_REP"],
                ["GRP_SCRIPE_SALES"]
            ),
            Staff(
                scripeTenantId,
                "scripe_fin_accountant",
                "staff.accountant@scripe-dev.local",
                "Omar",
                "Fathy",
                "+201000000109",
                "#SCR-FIN-007",
                ["T_SCRIPE_FIN_ACCT"],
                ["GRP_SCRIPE_FINANCE"]
            ),
            Staff(
                scripeTenantId,
                "scripe_hr_coordinator",
                "hr.coordinator@scripe-dev.local",
                "Salma",
                "Adel",
                "+201000000110",
                "#SCR-HRM-008",
                ["T_SCRIPE_HR_COORD"],
                ["GRP_SCRIPE_HR"]
            ),
            Staff(
                scripeTenantId,
                "scripe_venue_coord",
                "arena.coord@scripe-dev.local",
                "Kareem",
                "Gaber",
                "+201000000111",
                "#SCR-OPS-009",
                ["T_SCRIPE_VENUE_COORD"],
                ["GRP_SCRIPE_DEMO"]
            ),
            Staff(
                scripeTenantId,
                "scripe_crm_sdr",
                "sales.sdr@scripe-dev.local",
                "Farida",
                "Hassan",
                "+201000000112",
                "#SCR-REV-010",
                ["T_SCRIPE_CRM_SDR"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_auditor",
                "internal.auditor@scripe-dev.local",
                "Khaled",
                "Nassar",
                "+201000000113",
                "#SCR-AUD-011",
                ["T_SCRIPE_AUDITOR"],
                ["GRP_SCRIPE_AUDIT_READ"]
            ),
            Staff(
                scripeTenantId,
                "scripe_employee",
                "employee.baseline@scripe-dev.local",
                "Mazen",
                "Youssef",
                "+201000000114",
                "#SCR-EMP-012",
                ["T_SCRIPE_EMPLOYEE"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_mr_crm_hr",
                "mr.crm.hr@scripe-dev.local",
                "Laila",
                "Samir",
                "+201000000115",
                "#SCR-MR-001",
                ["T_SCRIPE_CRM_SALES_REP", "T_SCRIPE_HR_COORD"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_mr_crm_fin",
                "mr.crm.finance@scripe-dev.local",
                "Sherif",
                "Wagdy",
                "+201000000116",
                "#SCR-MR-002",
                ["T_SCRIPE_CRM_MANAGER", "T_SCRIPE_FIN_ACCT"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_mr_mgr_emp",
                "mr.mgr.employee@scripe-dev.local",
                "Hana",
                "Bayoumi",
                "+201000000117",
                "#SCR-MR-003",
                ["T_SCRIPE_CRM_MANAGER", "T_SCRIPE_EMPLOYEE"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_mr_rep_mgr",
                "mr.rep.manager@scripe-dev.local",
                "Ziad",
                "El-Kholy",
                "+201000000118",
                "#SCR-MR-004",
                ["T_SCRIPE_CRM_SALES_REP", "T_SCRIPE_CRM_MANAGER"],
                []
            ),
            Staff(
                scripeTenantId,
                "scripe_mr_pii_masked",
                "mr.pii.masked@scripe-dev.local",
                "Nada",
                "El-Shazly",
                "+201000000119",
                "#SCR-MR-005",
                ["T_SCRIPE_CRM_MANAGER"],
                ["GRP_SCRIPE_PII_MASKED"]
            ),
        ];

    private static ScripeInternalStaffAccountSpec Staff(
        Guid scripeTenantId,
        string username,
        string email,
        string firstName,
        string lastName,
        string phoneNumber,
        string staffCode,
        IReadOnlyList<string> roleCodes,
        IReadOnlyList<string> groupCodes
    ) =>
        new(
            DevSeedConstants.CreateDeterministicGuid(
                scripeTenantId,
                $"ScripeStaffAdmin:{username}",
                1
            ),
            username,
            email,
            firstName,
            lastName,
            phoneNumber,
            staffCode,
            roleCodes,
            groupCodes
        );
}
