using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Departmental user group seeding across provisioned development tenants.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedTenantUserGroupsAsync(
        IdentityDbContext context,
        TenantContentConfig tc,
        Guid actualSuperAdminId,
        CancellationToken ct
    )
    {
        // ── 4. Tenant User Groups ──
        var groupDefs = new[]
        {
            new
            {
                Code = $"GRP_{tc.Code}_COACH",
                NameEn = "Academy Coaches & Technical Staff",
                NameAr = "الجهاز الفني والمدربين",
                DescEn = "Head coaches, academy trainers, and trial evaluators",
                DescAr = "مدربو الأكاديمية وأخصائيو التقييم الفني",
            },
            new
            {
                Code = $"GRP_{tc.Code}_OPS",
                NameEn = "Facility & Operations Squad",
                NameAr = "فريق إدارة العمليات والتشغيل",
                DescEn = "Pitch supervisors, lighting and turf maintenance staff",
                DescAr = "مشرفو الملاعب وفريق صيانة العشب والإضاءة",
            },
            new
            {
                Code = $"GRP_{tc.Code}_MED",
                NameEn = "Sports Medicine & Performance Team",
                NameAr = "الفريق الطبي والعلاج الطبيعي",
                DescEn = "Physiotherapists, sports nutritionists, and injury recovery team",
                DescAr = "أخصائيو العلاج الطبيعي والتغذية والتأهيل الرياضي",
            },
        };

        foreach (var gd in groupDefs)
        {
            var grp = await context
                .UserGroups.IgnoreQueryFilters()
                .FirstOrDefaultAsync(g => g.Code == gd.Code && g.TenantId == tc.TenantId, ct);
            if (grp == null)
            {
                grp = new UserGroup
                {
                    Id = Guid.NewGuid(),
                    NameEn = gd.NameEn,
                    NameAr = gd.NameAr,
                    Code = gd.Code,
                    DescriptionEn = gd.DescEn,
                    DescriptionAr = gd.DescAr,
                    TenantId = tc.TenantId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-8),
                };
                await context.UserGroups.AddAsync(grp, ct);
                await context.SaveChangesAsync(ct);
            }

            if (
                !await context
                    .UserGroupMemberships.IgnoreQueryFilters()
                    .AnyAsync(
                        aug => aug.UserId == actualSuperAdminId && aug.UserGroupId == grp.Id,
                        ct
                    )
            )
            {
                await context.UserGroupMemberships.AddAsync(
                    new UserGroupMembership
                    {
                        Id = Guid.NewGuid(),
                        UserId = actualSuperAdminId,
                        UserGroupId = grp.Id,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
