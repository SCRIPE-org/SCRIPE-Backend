using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Internal SCRIPE staff specifications and operational user-group memberships for
/// commercial revenue and demo engineering teams.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedScripeInternalUserGroupsAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IReadOnlyList<Guid> memberAdminIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var groups = new[]
        {
            (
                Code: "GRP_SCRIPE_SALES",
                NameEn: "SCRIPE Commercial Revenue Team",
                NameAr: "فريق الإيرادات والمبيعات المؤسسية - سكرايب",
                DescEn: "Enterprise B2B sales directors and account executives managing EGP pipelines",
                DescAr: "مديرو المبيعات وممثلو الحسابات لإدارة الصفقات التجارية بالعملة المصرية"
            ),
            (
                Code: "GRP_SCRIPE_DEMO",
                NameEn: "SCRIPE Solutions & Demo Arena Ops",
                NameAr: "فريق الحلول وتشغيل ساحة العرض - سكرايب",
                DescEn: "Solutions engineers and showcase venue operators running live club demos",
                DescAr: "مهندسو الحلول ومشغلو ساحة العرض التجريبية للنوادي"
            ),
        };

        foreach (var gd in groups)
        {
            var group = await context
                .UserGroups.IgnoreQueryFilters()
                .FirstOrDefaultAsync(g => g.TenantId == scripeTenantId && g.Code == gd.Code, ct);

            if (group is null)
            {
                group = new UserGroup
                {
                    Id = Guid.NewGuid(),
                    TenantId = scripeTenantId,
                    Code = gd.Code,
                    NameEn = gd.NameEn,
                    NameAr = gd.NameAr,
                    DescriptionEn = gd.DescEn,
                    DescriptionAr = gd.DescAr,
                    IsActive = true,
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.UserGroups.AddAsync(group, ct);
                await context.SaveChangesAsync(ct);
            }

            foreach (var adminId in memberAdminIds.Distinct())
            {
                var exists = await context
                    .AdminUserGroups.IgnoreQueryFilters()
                    .AnyAsync(aug => aug.AdminId == adminId && aug.UserGroupId == group.Id, ct);

                if (!exists)
                {
                    await context.AdminUserGroups.AddAsync(
                        new AdminUserGroup
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
                            UserGroupId = group.Id,
                        },
                        ct
                    );
                }
            }

            await context.SaveChangesAsync(ct);
        }
    }

    private static IReadOnlyList<ScripeInternalStaffSpec> GetScripeStaffSpecs(
        Guid scripeTenantId
    ) =>
        [
            new ScripeInternalStaffSpec(
                AdminId: DevSeedConstants.GetScripeCrmManagerAdminId(scripeTenantId),
                RoleId: DevSeedConstants.GetScripeCrmManagerRoleId(scripeTenantId),
                RoleCode: "T_SCRIPE_CRM_MANAGER",
                RoleNameEn: "SCRIPE Commercial Director",
                RoleNameAr: "المدير التجاري لشركة سكرايب",
                RoleDescEn: "Manages SCRIPE B2B sales pipelines, enterprise deals, and stage approvals",
                RoleDescAr: "إدارة خطوط المبيعات المؤسسية والصفقات واعتمادات المراحل في سكرايب",
                Username: "scripe_crm_manager",
                Email: "sales.director@scripe-dev.local",
                FirstName: "Karim",
                LastName: "El-Naggar",
                PhoneNumber: "+201000000101",
                StaffCode: "#SCR-REV-002",
                PermissionSelector: p =>
                    p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "workspaces.crm.access"
                    || (
                        (p.Resource == "parties" || p.Resource == "party-people")
                        && p.Action == "view"
                    )
            ),
            new ScripeInternalStaffSpec(
                AdminId: DevSeedConstants.GetScripeCrmSalesRepAdminId(scripeTenantId),
                RoleId: DevSeedConstants.GetScripeCrmSalesRepRoleId(scripeTenantId),
                RoleCode: "T_SCRIPE_CRM_SALES_REP",
                RoleNameEn: "SCRIPE Enterprise Account Executive",
                RoleNameAr: "تنفيذي حسابات المؤسسات - سكرايب",
                RoleDescEn: "Qualifies inbound club leads and progresses commercial opportunities",
                RoleDescAr: "تأهيل العملاء المحتملين ومتابعة الفرص البيعية دون تجاوز المراحل",
                Username: "scripe_crm_rep",
                Email: "account.exec@scripe-dev.local",
                FirstName: "Nourhan",
                LastName: "Zaki",
                PhoneNumber: "+201000000102",
                StaffCode: "#SCR-REV-003",
                PermissionSelector: p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && p.Action == "manage")
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
                    && !(p.Resource == "crm.reports" && p.Action == "export"),
                ApplySalesRepFieldRestrictions: true
            ),
            new ScripeInternalStaffSpec(
                AdminId: DevSeedConstants.GetScripeVenueOpsAdminId(scripeTenantId),
                RoleId: DevSeedConstants.GetScripeVenueOpsRoleId(scripeTenantId),
                RoleCode: "T_SCRIPE_VENUE_OPS",
                RoleNameEn: "SCRIPE Demo Arena Coordinator",
                RoleNameAr: "منسق ساحة العرض التجريبية - سكرايب",
                RoleDescEn: "Operates SCRIPE Demo Arena showcase pitches, padel courts, and reservations",
                RoleDescAr: "تشغيل ملاعب ومرافق ساحة العرض التجريبية وحجوزات العروض التقديمية",
                Username: "scripe_venue_ops",
                Email: "demo.ops@scripe-dev.local",
                FirstName: "Mostafa",
                LastName: "Hamed",
                PhoneNumber: "+201000000103",
                StaffCode: "#SCR-OPS-004",
                PermissionSelector: p =>
                    p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
        ];
}
