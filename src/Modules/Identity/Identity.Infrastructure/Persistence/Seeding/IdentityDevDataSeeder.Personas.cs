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
            var (userId, roleId) = ResolvePersonaIds(tenantId, tenantCode, tpl.Suffix, i);
            personas.Add(
                new DepartmentalPersona(
                    userId,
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
                    DevSeedConstants.AhlyReadonlyAuditorUserId,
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
        await SeedSuspendedPersonaUserAsync(
            context,
            tenantId,
            tenantCode,
            hashedPassword,
            logger,
            ct
        );
    }

    private static (Guid UserId, Guid RoleId) ResolvePersonaIds(
        Guid tenantId,
        string tenantCode,
        string suffix,
        int index
    )
    {
        Guid userId;
        Guid roleId;

        if (suffix == "BOOKING" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyBookingCoordinatorUserId;
            roleId = DevSeedConstants.AhlyBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "CITY")
        {
            userId = DevSeedConstants.CityBookingCoordinatorUserId;
            roleId = DevSeedConstants.CityBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "FALCON")
        {
            userId = DevSeedConstants.FalconBookingCoordinatorUserId;
            roleId = DevSeedConstants.FalconBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "APEX")
        {
            userId = DevSeedConstants.ApexBookingCoordinatorUserId;
            roleId = DevSeedConstants.ApexBookingCoordinatorRoleId;
        }
        else if (suffix == "BOOKING" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsBookingCoordinatorUserId;
            roleId = DevSeedConstants.ArabContractorsBookingCoordinatorRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyFinanceOfficerUserId;
            roleId = DevSeedConstants.AhlyFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "CITY")
        {
            userId = DevSeedConstants.CityFinanceOfficerUserId;
            roleId = DevSeedConstants.CityFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "FALCON")
        {
            userId = DevSeedConstants.FalconFinanceOfficerUserId;
            roleId = DevSeedConstants.FalconFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "APEX")
        {
            userId = DevSeedConstants.ApexFinanceOfficerUserId;
            roleId = DevSeedConstants.ApexFinanceOfficerRoleId;
        }
        else if (suffix == "FINANCE" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsFinanceOfficerUserId;
            roleId = DevSeedConstants.ArabContractorsFinanceOfficerRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyFrontDeskUserId;
            roleId = DevSeedConstants.AhlyFrontDeskRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "FALCON")
        {
            userId = DevSeedConstants.FalconFrontDeskUserId;
            roleId = DevSeedConstants.FalconFrontDeskRoleId;
        }
        else if (suffix == "FRONT_DESK" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsFrontDeskUserId;
            roleId = DevSeedConstants.ArabContractorsFrontDeskRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyHeadCoachUserId;
            roleId = DevSeedConstants.AhlyHeadCoachRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "CITY")
        {
            userId = DevSeedConstants.CityHeadCoachUserId;
            roleId = DevSeedConstants.CityHeadCoachRoleId;
        }
        else if (suffix == "HEAD_COACH" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsHeadCoachUserId;
            roleId = DevSeedConstants.ArabContractorsHeadCoachRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyComplianceOfficerUserId;
            roleId = DevSeedConstants.AhlyComplianceOfficerRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "FALCON")
        {
            userId = DevSeedConstants.FalconComplianceOfficerUserId;
            roleId = DevSeedConstants.FalconComplianceOfficerRoleId;
        }
        else if (suffix == "DPO" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsComplianceOfficerUserId;
            roleId = DevSeedConstants.ArabContractorsComplianceOfficerRoleId;
        }
        else if (suffix == "CRM_MANAGER" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyCrmManagerUserId;
            roleId = DevSeedConstants.AhlyCrmManagerRoleId;
        }
        else if (suffix == "CRM_MANAGER" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsCrmManagerUserId;
            roleId = DevSeedConstants.ArabContractorsCrmManagerRoleId;
        }
        else if (suffix == "CRM_SALES_REP" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyCrmSalesRepUserId;
            roleId = DevSeedConstants.AhlyCrmSalesRepRoleId;
        }
        else if (suffix == "CRM_SALES_REP" && tenantCode == "ACFC")
        {
            userId = DevSeedConstants.ArabContractorsCrmSalesRepUserId;
            roleId = DevSeedConstants.ArabContractorsCrmSalesRepRoleId;
        }
        else if (suffix == "HR_MGR" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyHrMgrUserId;
            roleId = DevSeedConstants.AhlyHrMgrRoleId;
        }
        else if (suffix == "BRANCH_MGR" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyBranchMgrUserId;
            roleId = DevSeedConstants.AhlyBranchMgrRoleId;
        }
        else if (suffix == "HR_AUDITOR" && tenantCode == "AHLY")
        {
            userId = DevSeedConstants.AhlyHrAuditorUserId;
            roleId = DevSeedConstants.AhlyHrAuditorRoleId;
        }
        else
        {
            userId = DevSeedConstants.CreateDeterministicGuid(tenantId, "user", index + 10);
            roleId = DevSeedConstants.CreateDeterministicGuid(tenantId, "role", index + 10);
        }
        return (userId, roleId);
    }
}
