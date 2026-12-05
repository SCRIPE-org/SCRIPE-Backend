using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for OrganizationCore module.
/// Seeds legal entities, business units, branches, sites, departments, and teams
/// for each commercial development tenant and the internal SCRIPE showcase site.
/// </summary>
public class OrganizationCoreDevDataSeeder : IModuleDevDataSeeder
{
    /// <summary>Gets the owning module name for this development data seeder.</summary>
    public string ModuleName => "OrganizationCore";

    /// <summary>Gets the deterministic execution order for this development data seeder.</summary>
    public int Order => 30;

    /// <summary>
    /// Seeds deterministic multi-tenant OrganizationCore hierarchy and SCRIPE HQ showcase site records.
    /// </summary>
    /// <param name="serviceProvider">The root application service provider.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous development seeding operation.</returns>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("OrganizationCoreDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();
        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        var scripeTenant = tenantResolver is not null
            ? await tenantResolver.GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, ct)
            : null;

        var tenantConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                LegalName = "Al-Ahly Sports Club SAE",
                Country = "EG",
                RegNum = "EGY-SAE-1907",
                BuName = "Football & Athletics Operations",
                BranchName = "Gezira Main Campus",
                TimeZone = "Africa/Cairo",
                MainSiteId = DevSeedConstants.AhlyMainSiteId,
                MainSiteName = "Al-Ahly Olympic Complex / المقر الأولمبي الرئيسي",
                SecondSiteId = (Guid?)DevSeedConstants.AhlyEastSiteId,
                SecondSiteName = (string?)"Al-Ahly Nasr City Pitch Hub / فرع مدينة نصر",
                DeptCode = "DEPT-FTEA",
                DeptName = "First Team & Elite Academy",
                DeptNameAr = "الفريق الأول والأكاديمية النخبوية",
                TeamName = "Under-19 Youth Football Squad",
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                LegalName = "City Football Performance Group Ltd",
                Country = "GB",
                RegNum = "UK-CO-0892",
                BuName = "Performance Academies & Pitches",
                BranchName = "Manchester Etihad Training Ground",
                TimeZone = "Europe/London",
                MainSiteId = DevSeedConstants.CityMainSiteId,
                MainSiteName = "Etihad Campus Ground 1",
                SecondSiteId = (Guid?)null,
                SecondSiteName = (string?)null,
                DeptCode = "DEPT-YOUTH-DEV",
                DeptName = "Youth Development Academy",
                DeptNameAr = "أكاديمية تطوير الشباب",
                TeamName = "City Elite Development Squad",
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                LegalName = "Desert Falcons Racquet Sports LLC",
                Country = "AE",
                RegNum = "DED-LLC-4491",
                BuName = "Racquet Sports Operations",
                BranchName = "Dubai Al Barsha South Club",
                TimeZone = "Asia/Dubai",
                MainSiteId = DevSeedConstants.FalconMainSiteId,
                MainSiteName = "Falcons Court Pavilion",
                SecondSiteId = (Guid?)null,
                SecondSiteName = (string?)null,
                DeptCode = "DEPT-PADEL-ACAD",
                DeptName = "Padel Academy & Tournaments",
                DeptNameAr = "أكاديمية البادل والبطولات",
                TeamName = "Padel Premier League Team",
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                LegalName = "Apex Aquatics Athletic Holdings Inc",
                Country = "US",
                RegNum = "DEL-INC-5512",
                BuName = "Aquatic Facilities & Wellness",
                BranchName = "Austin Champions Complex",
                TimeZone = "America/Chicago",
                MainSiteId = DevSeedConstants.ApexMainSiteId,
                MainSiteName = "Apex Aquatic Arena",
                SecondSiteId = (Guid?)null,
                SecondSiteName = (string?)null,
                DeptCode = "DEPT-AQUATICS",
                DeptName = "Aquatics & Swim Team Operations",
                DeptNameAr = "عمليات السباحة والرياضات المائية",
                TeamName = "Junior Olympic Swim Squad",
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                LegalName = "Alexandria Youth Athletic Foundation",
                Country = "EG",
                RegNum = "NGO-EGY-2015",
                BuName = "Grassroots Development Hub",
                BranchName = "Alexandria Sports Complex",
                TimeZone = "Africa/Cairo",
                MainSiteId = DevSeedConstants.CommunityMainSiteId,
                MainSiteName = "Community Youth Center Ground",
                SecondSiteId = (Guid?)null,
                SecondSiteName = (string?)null,
                DeptCode = "DEPT-GRASSROOTS",
                DeptName = "Grassroots Coaching Unit",
                DeptNameAr = "وحدة التدريب للناشئين",
                TeamName = "Alexandria Grassroots Stars",
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                LegalName = "Arab Contractors Sporting Club (El-Mokawloon El-Arab)",
                Country = "EG",
                RegNum = "EGY-ACFC-1973",
                BuName = "Football & Multi-Sport Operations",
                BranchName = "Nasr City Main Campus",
                TimeZone = "Africa/Cairo",
                MainSiteId = DevSeedConstants.ArabContractorsMainSiteId,
                MainSiteName = "Othman Ahmed Othman Stadium (Nasr City) / ستاد عثمان أحمد عثمان (مدينة نصر)",
                SecondSiteId = (Guid?)DevSeedConstants.ArabContractorsEastSiteId,
                SecondSiteName = (string?)
                    "Arab Contractors 5th Settlement Branch / فرع التجمع الخامس",
                DeptCode = "DEPT-FOOTBALL",
                DeptName = "First Team & Youth Football Academy",
                DeptNameAr = "قطاع كرة القدم وأكاديمية الناشئين",
                TeamName = "Arab Contractors U-21 Elite Squad",
            },
        }.ToList();

        if (scripeTenant is not null)
        {
            tenantConfigs.Add(
                new
                {
                    TenantId = scripeTenant.Id,
                    LegalName = "SCRIPE Sports Technology SAE",
                    Country = InternalTenantConstants.ScripeCountryCode,
                    RegNum = "EGY-SCRIPE-2025",
                    BuName = "Platform Commercial & Demo Operations",
                    BranchName = "Cairo HQ & Showcase Hub",
                    TimeZone = InternalTenantConstants.ScripeTimeZone,
                    MainSiteId = DevSeedConstants.GetScripeDemoSiteId(scripeTenant.Id),
                    MainSiteName = "SCRIPE Cairo HQ & Demo Arena / مقر سكرايب وساحة العرض",
                    SecondSiteId = (Guid?)null,
                    SecondSiteName = (string?)null,
                    DeptCode = "DEPT-REVENUE",
                    DeptName = "Enterprise Revenue & Solutions Ops",
                    DeptNameAr = "عمليات الإيرادات والحلول المؤسسية",
                    TeamName = "MENA Commercial & Demo Engineering",
                }
            );
        }

        foreach (var tc in tenantConfigs)
        {
            // 1. Legal Entity
            var legalEntity = await context
                .LegalEntities.IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.TenantId == tc.TenantId, ct);

            if (legalEntity == null)
            {
                legalEntity = new LegalEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    Name = tc.LegalName,
                    Country = tc.Country,
                    RegistrationNumber = tc.RegNum,
                    DefaultTimeZone = tc.TimeZone,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.LegalEntities.AddAsync(legalEntity, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Business Unit
            var bu = await context
                .BusinessUnits.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.TenantId == tc.TenantId, ct);

            if (bu == null)
            {
                bu = new BusinessUnit
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    Name = tc.BuName,
                    LegalEntityId = legalEntity.Id,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.BusinessUnits.AddAsync(bu, ct);
                await context.SaveChangesAsync(ct);
            }

            // 3. Branch (Main + AHLY Second Branch for Branch-Scope Isolation)
            var mainBranchId =
                tc.TenantId == DevSeedConstants.AhlyTenantId
                    ? DevSeedConstants.AhlyMainBranchId
                    : DevSeedConstants.CreateDeterministicGuid(tc.TenantId, "branch", 1);

            var branch = await context
                .Branches.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    b =>
                        b.Id == mainBranchId
                        || (b.TenantId == tc.TenantId && b.Name == tc.BranchName),
                    ct
                );

            if (branch == null)
            {
                branch = new Branch
                {
                    Id = mainBranchId,
                    TenantId = tc.TenantId,
                    Name = tc.BranchName,
                    BusinessUnitId = bu.Id,
                    TimeZone = tc.TimeZone,
                    NormalizedSearchName = tc.BranchName.ToUpperInvariant(),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Branches.AddAsync(branch, ct);
                await context.SaveChangesAsync(ct);
            }

            Branch? eastBranch = null;
            if (tc.TenantId == DevSeedConstants.AhlyTenantId)
            {
                eastBranch = await context
                    .Branches.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        b =>
                            b.Id == DevSeedConstants.AhlyEastBranchId
                            || (b.TenantId == tc.TenantId && b.Name == "Nasr City Sports City"),
                        ct
                    );
                if (eastBranch == null)
                {
                    eastBranch = new Branch
                    {
                        Id = DevSeedConstants.AhlyEastBranchId,
                        TenantId = tc.TenantId,
                        Name = "Nasr City Sports City",
                        BusinessUnitId = bu.Id,
                        TimeZone = tc.TimeZone,
                        NormalizedSearchName = "NASR CITY SPORTS CITY",
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.Branches.AddAsync(eastBranch, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            // 4. Sites (Deterministic IDs for VenueProfile cross-module linkage)
            var mainSite = await context
                .Sites.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    s =>
                        s.Id == tc.MainSiteId
                        || (s.TenantId == tc.TenantId && s.Name == tc.MainSiteName),
                    ct
                );
            if (mainSite == null)
            {
                mainSite = new Site
                {
                    Id = tc.MainSiteId,
                    TenantId = tc.TenantId,
                    Name = tc.MainSiteName,
                    BranchId = branch.Id,
                    TimeZone = tc.TimeZone,
                    Address = branch.Name,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Sites.AddAsync(mainSite, ct);
                logger.LogInformation(
                    "Seeded OrganizationCore Site: {SiteName} [{SiteId}] for Tenant {TenantId}",
                    tc.MainSiteName,
                    tc.MainSiteId,
                    tc.TenantId
                );
            }

            if (tc.SecondSiteId.HasValue && tc.SecondSiteName != null)
            {
                var secondSiteBranchId = eastBranch?.Id ?? branch.Id;
                var secondSite = await context
                    .Sites.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(s => s.Id == tc.SecondSiteId.Value, ct);
                if (secondSite == null)
                {
                    secondSite = new Site
                    {
                        Id = tc.SecondSiteId.Value,
                        TenantId = tc.TenantId,
                        Name = tc.SecondSiteName,
                        BranchId = secondSiteBranchId,
                        TimeZone = tc.TimeZone,
                        Address = tc.SecondSiteName,
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.Sites.AddAsync(secondSite, ct);
                    logger.LogInformation(
                        "Seeded Second OrganizationCore Site: {SiteName} [{SiteId}]",
                        tc.SecondSiteName,
                        tc.SecondSiteId.Value
                    );
                }
            }

            // 5. Department (Main + Hierarchical Departments for AHLY)
            var mainDeptId =
                tc.TenantId == DevSeedConstants.AhlyTenantId
                    ? DevSeedConstants.AhlyCoachingDeptId
                    : DevSeedConstants.CreateDeterministicGuid(tc.TenantId, "dept", 1);

            var dept = await context
                .Departments.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    d => d.Id == mainDeptId || (d.TenantId == tc.TenantId && d.Code == tc.DeptCode),
                    ct
                );

            if (dept == null)
            {
                dept = new Department
                {
                    Id = mainDeptId,
                    TenantId = tc.TenantId,
                    Code = tc.DeptCode,
                    Name = tc.DeptName,
                    NameEn = tc.DeptName,
                    NameAr = tc.DeptNameAr,
                    BranchId = branch.Id,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-8),
                };
                await context.Departments.AddAsync(dept, ct);
                await context.SaveChangesAsync(ct);
            }

            if (tc.TenantId == DevSeedConstants.AhlyTenantId)
            {
                var ahlyExtraDepts = new[]
                {
                    new
                    {
                        Id = DevSeedConstants.AhlyYouthCoachingDeptId,
                        Code = "DEPT-YOUTH-COACH",
                        NameEn = "Youth Academy Coaching",
                        NameAr = "تدريب أكاديمية الناشئين",
                        BranchId = branch.Id,
                        ParentId = (Guid?)dept.Id,
                    },
                    new
                    {
                        Id = DevSeedConstants.AhlyMedicalDeptId,
                        Code = "DEPT-MEDICAL",
                        NameEn = "Sports Medicine & Rehabilitation",
                        NameAr = "الطب الرياضي والتأهيل",
                        BranchId = branch.Id,
                        ParentId = (Guid?)null,
                    },
                    new
                    {
                        Id = DevSeedConstants.AhlyFinanceDeptId,
                        Code = "DEPT-FINANCE",
                        NameEn = "Finance & Payroll Administration",
                        NameAr = "الإدارة المالية والرواتب",
                        BranchId = branch.Id,
                        ParentId = (Guid?)null,
                    },
                    new
                    {
                        Id = DevSeedConstants.AhlyOpsDeptId,
                        Code = "DEPT-OPERATIONS",
                        NameEn = "Nasr City Facility Operations",
                        NameAr = "عمليات منشآت فرع مدينة نصر",
                        BranchId = eastBranch?.Id ?? branch.Id,
                        ParentId = (Guid?)null,
                    },
                };

                foreach (var ed in ahlyExtraDepts)
                {
                    var existingEd = await context
                        .Departments.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(
                            d => d.Id == ed.Id || (d.TenantId == tc.TenantId && d.Code == ed.Code),
                            ct
                        );
                    if (existingEd == null)
                    {
                        await context.Departments.AddAsync(
                            new Department
                            {
                                Id = ed.Id,
                                TenantId = tc.TenantId,
                                Code = ed.Code,
                                Name = ed.NameEn,
                                NameEn = ed.NameEn,
                                NameAr = ed.NameAr,
                                BranchId = ed.BranchId,
                                ParentDepartmentId = ed.ParentId,
                                IsActive = true,
                                CreatedAt = DateTime.UtcNow.AddMonths(-8),
                            },
                            ct
                        );
                    }
                }
                await context.SaveChangesAsync(ct);
            }

            // 6. Team
            var team = await context
                .Teams.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.TenantId == tc.TenantId, ct);

            if (team == null)
            {
                team = new Team
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    Name = tc.TeamName,
                    DepartmentId = dept.Id,
                    CreatedAt = DateTime.UtcNow.AddMonths(-8),
                };
                await context.Teams.AddAsync(team, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("OrganizationCore dev test data seeding completed successfully ✅");
    }
}
