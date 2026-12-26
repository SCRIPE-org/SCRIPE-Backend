using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Per-tenant orchestration for seeding multi-department operational development personas.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedDepartmentalPersonasForTenantAsync(
        IdentityDbContext context,
        Guid tenantId,
        string tenantCode,
        string hashedPassword,
        List<Permission> tenantEligiblePerms,
        ILogger logger,
        CancellationToken ct
    )
    {
        var personas = new List<DepartmentalPersona>();
        var roleTemplates = GetAllDepartmentalRoleTemplates();
        var tenantNames = GetTenantPersonaNames(tenantCode);
        var phonePrefix = GetTenantPhonePrefix(tenantCode);

        for (int i = 0; i < roleTemplates.Count; i++)
        {
            var tpl = roleTemplates[i];
            var (first, last) = tenantNames[i % tenantNames.Length];
            var phone = $"{phonePrefix}{1000 + i:D4}";
            var (adminId, roleId) = ResolvePersonaIds(tenantId, tenantCode, tpl.Suffix, i);
            personas.Add(
                new DepartmentalPersona(
                    adminId,
                    roleId,
                    tpl.Suffix,
                    tpl.NameEn,
                    tpl.NameAr,
                    tpl.DescEn,
                    tpl.DescAr,
                    $"{tenantCode.ToLower()}_{tpl.Suffix.ToLower()}",
                    $"{tenantCode.ToLower()}.{tpl.Suffix.ToLower()}@scripe-dev.local",
                    first,
                    last,
                    phone,
                    tpl.Selector
                )
            );
        }

        // Single-Page Read-Only Auditor (AHLY strictly)
        if (tenantCode == "AHLY")
        {
            personas.Add(
                new DepartmentalPersona(
                    DevSeedConstants.AhlyReadonlyAuditorAdminId,
                    DevSeedConstants.AhlyReadonlyAuditorRoleId,
                    "AUDITOR",
                    "Read-Only Quality Auditor",
                    "مدقق الجودة والامتثال (قراءة فقط)",
                    "Strict read-only single-page inspection across Venue Dashboard and Contacts with zero mutation access",
                    "فحص وتدقيق قراءة فقط للوحة تحكم الملاعب وجهات الاتصال بدون أي صلاحية تعديل",
                    "ahlyauditor",
                    "ahly.auditor@scripe-dev.local",
                    "Tarek",
                    "Yehia",
                    "+201011113336",
                    p =>
                        (p.Resource == "venue-dashboard" && p.Action == "view")
                        || (p.Resource == "contacts" && p.Action == "view")
                )
            );
        }

        await ProvisionDepartmentalPersonasAsync(
            context,
            tenantId,
            tenantCode,
            hashedPassword,
            tenantEligiblePerms,
            personas,
            logger,
            ct
        );
        await SeedSuspendedPersonaAdminAsync(
            context,
            tenantId,
            tenantCode,
            hashedPassword,
            logger,
            ct
        );
    }

    private static (Guid AdminId, Guid RoleId) ResolvePersonaIds(
        Guid tenantId,
        string tenantCode,
        string suffix,
        int index
    )
    {
        Guid adminId;
        Guid roleId;

        if (suffix == "BOOKING" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyBookingCoordinatorAdminId;
            roleId = DevSeedConstants.AhlyBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "CITY")
        {
            adminId = DevSeedConstants.CityBookingCoordinatorAdminId;
            roleId = DevSeedConstants.CityBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "FALCON")
        {
            adminId = DevSeedConstants.FalconBookingCoordinatorAdminId;
            roleId = DevSeedConstants.FalconBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "APEX")
        {
            adminId = DevSeedConstants.ApexBookingCoordinatorAdminId;
            roleId = DevSeedConstants.ApexBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsBookingCoordinatorAdminId;
            roleId = DevSeedConstants.ArabContractorsBookingCoordinatorRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyFinanceOfficerAdminId;
            roleId = DevSeedConstants.AhlyFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "CITY")
        {
            adminId = DevSeedConstants.CityFinanceOfficerAdminId;
            roleId = DevSeedConstants.CityFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "FALCON")
        {
            adminId = DevSeedConstants.FalconFinanceOfficerAdminId;
            roleId = DevSeedConstants.FalconFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "APEX")
        {
            adminId = DevSeedConstants.ApexFinanceOfficerAdminId;
            roleId = DevSeedConstants.ApexFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsFinanceOfficerAdminId;
            roleId = DevSeedConstants.ArabContractorsFinanceOfficerRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyFrontDeskAdminId;
            roleId = DevSeedConstants.AhlyFrontDeskRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "FALCON")
        {
            adminId = DevSeedConstants.FalconFrontDeskAdminId;
            roleId = DevSeedConstants.FalconFrontDeskRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsFrontDeskAdminId;
            roleId = DevSeedConstants.ArabContractorsFrontDeskRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyHeadCoachAdminId;
            roleId = DevSeedConstants.AhlyHeadCoachRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "CITY")
        {
            adminId = DevSeedConstants.CityHeadCoachAdminId;
            roleId = DevSeedConstants.CityHeadCoachRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsHeadCoachAdminId;
            roleId = DevSeedConstants.ArabContractorsHeadCoachRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyComplianceOfficerAdminId;
            roleId = DevSeedConstants.AhlyComplianceOfficerRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "FALCON")
        {
            adminId = DevSeedConstants.FalconComplianceOfficerAdminId;
            roleId = DevSeedConstants.FalconComplianceOfficerRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsComplianceOfficerAdminId;
            roleId = DevSeedConstants.ArabContractorsComplianceOfficerRoleId;
        }
        else if (suffix == "CRM_MANAGER" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyCrmManagerAdminId;
            roleId = DevSeedConstants.AhlyCrmManagerRoleId;
        }
        else if (suffix == "CRM_MANAGER" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsCrmManagerAdminId;
            roleId = DevSeedConstants.ArabContractorsCrmManagerRoleId;
        }
        else if (suffix == "CRM_SALES_REP" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyCrmSalesRepAdminId;
            roleId = DevSeedConstants.AhlyCrmSalesRepRoleId;
        }
        else if (suffix == "CRM_SALES_REP" && tenantCode == "ACFC")
        {
            adminId = DevSeedConstants.ArabContractorsCrmSalesRepAdminId;
            roleId = DevSeedConstants.ArabContractorsCrmSalesRepRoleId;
        }
        else if (suffix == "HR_MGR" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyHrMgrAdminId;
            roleId = DevSeedConstants.AhlyHrMgrRoleId;
        }
        else if (suffix == "BRANCH_MGR" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyBranchMgrAdminId;
            roleId = DevSeedConstants.AhlyBranchMgrRoleId;
        }
        else if (suffix == "HR_AUDITOR" && tenantCode == "AHLY")
        {
            adminId = DevSeedConstants.AhlyHrAuditorAdminId;
            roleId = DevSeedConstants.AhlyHrAuditorRoleId;
        }
        else
        {
            adminId = DevSeedConstants.CreateDeterministicGuid(tenantId, "admin", index + 10);
            roleId = DevSeedConstants.CreateDeterministicGuid(tenantId, "role", index + 10);
        }
        return (adminId, roleId);
    }
}
