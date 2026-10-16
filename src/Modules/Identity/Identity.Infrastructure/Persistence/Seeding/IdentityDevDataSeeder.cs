using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Modular development data seeder for Identity.
/// Seeds realistic platform admins, roles, user groups, and multi-tenant structures
/// with both activated and pending-activation accounts.
/// </summary>
public class IdentityDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Identity";
    public int Order => 10;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentityDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var hashedPassword = passwordHasher.Hash(DevSeedConstants.DefaultPassword);

        // ── 1. Platform Super Admins ──────────────────────────────────────────
        await SeedPlatformAdminsAsync(context, hashedPassword, logger, ct);

        // ── 2. Tenants Hierarchy ──────────────────────────────────────────────
        await SeedTenantsAsync(context, logger, ct);

        // ── 3. Tenant Content (Roles, Admins, Assignments, Groups) ───────────
        await SeedTenantContentAsync(context, hashedPassword, logger, ct);

        // ── 4. End Users (Portal Athletes, Coaches, Parents) ──────────────────
        await SeedEndUsersAsync(context, hashedPassword, logger, ct);

        // ── 5. System Audit Logs ──────────────────────────────────────────────
        await SeedAuditLogsAsync(context, logger, ct);

        // ── 6. Identity Providers (OIDC / OAuth2 SSO) ─────────────────────────
        await SeedIdentityProvidersAsync(context, logger, ct);

        // ── 7. OAuth Applications (Mobile App & Client Portals) ───────────────
        await SeedOAuthApplicationsAsync(context, logger, ct);

        logger.LogInformation("Identity dev test data seeding completed successfully ✅");
    }

    private static async Task SeedPlatformAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSuper = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
            a => a.Id == DevSeedConstants.PlatformSuperAdminId || a.Username == "superadmin", ct);
        Guid superAdminId;
        if (existingSuper == null)
        {
            var superAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformSuperAdminId,
                Username = "superadmin",
                Email = "superadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "SuperAdmin",
                PhoneNumber = "+201000000001",
                PasswordHash = hashedPassword,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-12)
            };
            await context.Admins.AddAsync(superAdmin, ct);
            superAdminId = superAdmin.Id;
            logger.LogInformation("Seeded Platform SuperAdmin (superadmin@scripe-dev.local)");
        }
        else
        {
            existingSuper.PasswordHash = hashedPassword;
            existingSuper.IsActive = true;
            existingSuper.IsAccountActivated = true;
            superAdminId = existingSuper.Id;
        }

        var existingOps = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
            a => a.Id == DevSeedConstants.PlatformOpsAdminId || a.Username == "opsadmin", ct);
        Guid opsAdminId;
        if (existingOps == null)
        {
            var opsAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformOpsAdminId,
                Username = "opsadmin",
                Email = "opsadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "Operations",
                PhoneNumber = "+201000000002",
                PasswordHash = hashedPassword,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            };
            await context.Admins.AddAsync(opsAdmin, ct);
            opsAdminId = opsAdmin.Id;
            logger.LogInformation("Seeded Platform OpsAdmin (opsadmin@scripe-dev.local)");
        }
        else
        {
            existingOps.PasswordHash = hashedPassword;
            existingOps.IsActive = true;
            existingOps.IsAccountActivated = true;
            opsAdminId = existingOps.Id;
        }

        var existingAuditor = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
            a => a.Id == DevSeedConstants.PlatformAuditorAdminId || a.Username == "auditor", ct);
        Guid auditorAdminId;
        if (existingAuditor == null)
        {
            var auditorAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformAuditorAdminId,
                Username = "auditor",
                Email = "auditor@scripe-dev.local",
                FirstName = "Security",
                LastName = "Auditor",
                PhoneNumber = "+201000000003",
                PasswordHash = hashedPassword,
                TenantId = null,
                IsSuperAdmin = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3)
            };
            await context.Admins.AddAsync(auditorAdmin, ct);
            auditorAdminId = auditorAdmin.Id;
            logger.LogInformation("Seeded Platform Auditor (auditor@scripe-dev.local)");
        }
        else
        {
            existingAuditor.PasswordHash = hashedPassword;
            existingAuditor.IsActive = true;
            existingAuditor.IsAccountActivated = true;
            auditorAdminId = existingAuditor.Id;
        }

        var existingSupport = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
            a => a.Id == DevSeedConstants.PlatformSupportAdminId || a.Username == "platformsupport", ct);
        Guid supportAdminId;
        if (existingSupport == null)
        {
            var supportAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformSupportAdminId,
                Username = "platformsupport",
                Email = "platform.support@scripe-dev.local",
                FirstName = "Layla",
                LastName = "Tarek",
                PhoneNumber = "+201000000004",
                PasswordHash = hashedPassword,
                TenantId = null,
                IsSuperAdmin = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3)
            };
            await context.Admins.AddAsync(supportAdmin, ct);
            supportAdminId = supportAdmin.Id;
            logger.LogInformation("Seeded Platform Support Specialist (platform.support@scripe-dev.local)");
        }
        else
        {
            existingSupport.PasswordHash = hashedPassword;
            existingSupport.IsActive = true;
            existingSupport.IsAccountActivated = true;
            supportAdminId = existingSupport.Id;
        }

        await context.SaveChangesAsync(ct);

        // Platform Roles
        var superAdminRole = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);
        if (superAdminRole != null)
        {
            if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == superAdminId && ar.RoleId == superAdminRole.Id, ct))
            {
                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = superAdminId,
                    RoleId = superAdminRole.Id,
                    TenantId = null,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12)
                }, ct);
            }

            if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == opsAdminId && ar.RoleId == superAdminRole.Id, ct))
            {
                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = opsAdminId,
                    RoleId = superAdminRole.Id,
                    TenantId = null,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
                }, ct);
            }
        }

        var defaultRole = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);
        if (defaultRole != null)
        {
            if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == auditorAdminId && ar.RoleId == defaultRole.Id, ct))
            {
                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = auditorAdminId,
                    RoleId = defaultRole.Id,
                    TenantId = null,
                    InheritToChildren = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-3)
                }, ct);
            }
        }

        // Platform Support Role (Read-only cross-tenant customer assistance and telemetry)
        var supportRole = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == "PLATFORM_SUPPORT", ct);
        if (supportRole == null)
        {
            supportRole = new Role
            {
                Id = DevSeedConstants.PlatformSupportRoleId,
                NameEn = "Platform Support Specialist",
                NameAr = "أخصائي الدعم الفني للمنصة",
                Code = "PLATFORM_SUPPORT",
                DescriptionEn = "Cross-tenant customer service and diagnostics with read-only access",
                DescriptionAr = "خدمة العملاء والدعم الفني للمستأجرين بصلاحيات قراءة فقط",
                TenantId = null,
                IsSystem = true,
                IsDeletable = false,
                IsActive = true,
                Priority = 200,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            };
            await context.Roles.AddAsync(supportRole, ct);
            await context.SaveChangesAsync(ct);

            var allPerms = await context.Permissions.AsNoTracking().ToListAsync(ct);
            var supportPermCandidates = allPerms
                .Where(p => p.Action == "view" || p.Action == "view_details")
                .Where(p => p.Resource == "admins" || p.Resource == "tenants" || p.Resource == "parties" || p.Resource == "facilities" || p.Resource == "reservations" || p.Resource == "subscriptions" || p.Resource == "invoices" || p.Resource == "audit-logs" || p.Resource == "compliance_dashboard")
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .ToList();

            var supportRolePerms = supportPermCandidates.Select(p => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = supportRole.Id,
                PermissionId = p.Id,
                ScopeOverride = "global",
                RestrictedFieldsJson = "[]",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            }).ToList();

            if (supportRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(supportRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == supportAdminId && ar.RoleId == supportRole.Id, ct))
        {
            await context.AdminRoles.AddAsync(new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = supportAdminId,
                RoleId = supportRole.Id,
                TenantId = null,
                InheritToChildren = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3)
            }, ct);
            await context.SaveChangesAsync(ct);
        }

        // Platform User Groups
        var opsGroup = await context.UserGroups.IgnoreQueryFilters().FirstOrDefaultAsync(g => g.Code == "GLOBAL_OPS" && g.TenantId == null, ct);
        if (opsGroup == null)
        {
            opsGroup = new UserGroup
            {
                Id = Guid.NewGuid(),
                NameEn = "Global Operations Squad",
                NameAr = "فريق العمليات العامة",
                Code = "GLOBAL_OPS",
                DescriptionEn = "Core infrastructure and operations engineers",
                DescriptionAr = "مهندسو البنية التحتية والعمليات المركزية",
                TenantId = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            };
            await context.UserGroups.AddAsync(opsGroup, ct);
            await context.SaveChangesAsync(ct);
        }

        if (!await context.AdminUserGroups.IgnoreQueryFilters().AnyAsync(aug => aug.AdminId == opsAdminId && aug.UserGroupId == opsGroup.Id, ct))
        {
            await context.AdminUserGroups.AddAsync(new AdminUserGroup
            {
                Id = Guid.NewGuid(),
                AdminId = opsAdminId,
                UserGroupId = opsGroup.Id
            }, ct);
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedTenantsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantDefinitions = new[]
        {
            new
            {
                Id = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                Name = "Al-Ahly Sports Academy / أكاديمية الأهلي الرياضية",
                Description = "Premier multi-sport academy and Olympic facility operations in Egypt",
                Address = "Gezira Sporting District, Cairo, Egypt",
                CountryCode = "EG",
                Timezone = "Africa/Cairo",
                Currency = "EGP",
                Language = "ar",
                DateFormat = "yyyy-MM-dd",
                EditionName = "Enterprise",
                CompanyName = "Al-Ahly Sporting Club",
                PrimaryColor = "#C4122F",
                SecondaryColor = "#800A1D",
                LoginHeadline = "Al-Ahly Club Sports Platform",
                LoginSubtitle = "Olympic Academy & Facility Operations OS"
            },
            new
            {
                Id = DevSeedConstants.CityTenantId,
                Code = "CITY",
                Name = "City Football Performance Club",
                Description = "Professional training ground and performance pitch center",
                Address = "Etihad Campus Way, Manchester, UK",
                CountryCode = "GB",
                Timezone = "Europe/London",
                Currency = "GBP",
                Language = "en",
                DateFormat = "dd/MM/yyyy",
                EditionName = "Pro",
                CompanyName = "City Football Group",
                PrimaryColor = "#6CABDD",
                SecondaryColor = "#1C2C5B",
                LoginHeadline = "City Football Training Operations",
                LoginSubtitle = "Elite Player Development & Pitch Booking"
            },
            new
            {
                Id = DevSeedConstants.FalconTenantId,
                Code = "FALCON",
                Name = "Desert Falcons Tennis & Padel Club",
                Description = "Premier racquet facility with panoramic padel courts and clay tennis courts",
                Address = "Al Barsha South Sports Boulevard, Dubai, UAE",
                CountryCode = "AE",
                Timezone = "Asia/Dubai",
                Currency = "AED",
                Language = "en",
                DateFormat = "dd-MM-yyyy",
                EditionName = "Ultra",
                CompanyName = "Desert Falcons Racquet Club",
                PrimaryColor = "#E5A93C",
                SecondaryColor = "#1E293B",
                LoginHeadline = "Desert Falcons Racquet Performance",
                LoginSubtitle = "Premier Padel & Tennis Scheduling"
            },
            new
            {
                Id = DevSeedConstants.ApexTenantId,
                Code = "APEX",
                Name = "Apex Aquatics & Fitness Complex",
                Description = "Olympic indoor aquatic center, recovery suites, and fitness gymnasium",
                Address = "100 Champions Way, Austin, TX, USA",
                CountryCode = "US",
                Timezone = "America/Chicago",
                Currency = "USD",
                Language = "en",
                DateFormat = "MM/dd/yyyy",
                EditionName = "Pro",
                CompanyName = "Apex Aquatics & Fitness",
                PrimaryColor = "#0D9488",
                SecondaryColor = "#111827",
                LoginHeadline = "Apex Aquatics Center",
                LoginSubtitle = "State-of-the-art Aquatics & Wellness"
            },
            new
            {
                Id = DevSeedConstants.CommunityTenantId,
                Code = "COMMUNITY",
                Name = "Community Youth Sports Hub",
                Description = "Grassroots youth sports charity and athletic talent development",
                Address = "Community Park Road, Alexandria, Egypt",
                CountryCode = "EG",
                Timezone = "Africa/Cairo",
                Currency = "EGP",
                Language = "ar",
                DateFormat = "yyyy-MM-dd",
                EditionName = "Free",
                CompanyName = "Alexandria Youth Community",
                PrimaryColor = "#16A34A",
                SecondaryColor = "#14532D",
                LoginHeadline = "Community Youth Sports",
                LoginSubtitle = "Empowering the Next Generation of Athletes"
            }
        };

        foreach (var def in tenantDefinitions)
        {
            var existing = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == def.Id, ct);
            if (existing == null)
            {
                var tenant = new Tenant
                {
                    Id = def.Id,
                    Code = def.Code,
                    Name = def.Name,
                    Description = def.Description,
                    Address = def.Address,
                    CountryCode = def.CountryCode,
                    TimeZone = def.Timezone,
                    EditionName = def.EditionName,
                    ParentTenantId = null,
                    HierarchyLevel = 0,
                    HierarchyPath = $"/{def.Id}/",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                };
                await context.Tenants.AddAsync(tenant, ct);
                logger.LogInformation("Seeded Tenant: {Name} [{Code}]", def.Name, def.Code);
            }
            else
            {
                existing.CountryCode = def.CountryCode;
                existing.TimeZone = def.Timezone;
                existing.EditionName = def.EditionName;
            }

            var settings = await context.TenantSettings.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == def.Id, ct);
            if (settings == null)
            {
                settings = new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = def.Id,
                    VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
                    CompanyName = def.CompanyName,
                    PrimaryColor = def.PrimaryColor,
                    SecondaryColor = def.SecondaryColor,
                    LoginHeadline = def.LoginHeadline,
                    LoginSubtitle = def.LoginSubtitle,
                    MaxAdmins = 50,
                    MaxRoles = 20,
                    PasswordMinLength = 8,
                    PasswordRequireUppercase = true,
                    PasswordRequireNumber = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                };
                await context.TenantSettings.AddAsync(settings, ct);
            }
            else
            {
                settings.CompanyName = def.CompanyName;
                settings.PrimaryColor = def.PrimaryColor;
                settings.SecondaryColor = def.SecondaryColor;
                settings.LoginHeadline = def.LoginHeadline;
                settings.LoginSubtitle = def.LoginSubtitle;
            }
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedTenantContentAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var allPermissions = await context.Permissions.AsNoTracking().ToListAsync(ct);

        var tenantConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                SuperAdminId = DevSeedConstants.AhlySuperAdminId,
                PendingAdminId = DevSeedConstants.AhlyPendingAdminId,
                AdminEmail = "ahly.admin@scripe-dev.local",
                PendingEmail = "ahly.assistant@scripe-dev.local",
                AdminFirst = "Ahmed",
                AdminLast = "El-Shenawy",
                PendingFirst = "Hossam",
                PendingLast = "Ashour"
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                Code = "CITY",
                SuperAdminId = DevSeedConstants.CitySuperAdminId,
                PendingAdminId = DevSeedConstants.CityPendingAdminId,
                AdminEmail = "city.admin@scripe-dev.local",
                PendingEmail = "city.assistant@scripe-dev.local",
                AdminFirst = "Oliver",
                AdminLast = "Sterling",
                PendingFirst = "Marcus",
                PendingLast = "Vance"
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Code = "FALCON",
                SuperAdminId = DevSeedConstants.FalconSuperAdminId,
                PendingAdminId = DevSeedConstants.FalconPendingAdminId,
                AdminEmail = "falcon.admin@scripe-dev.local",
                PendingEmail = "falcon.assistant@scripe-dev.local",
                AdminFirst = "Rashid",
                AdminLast = "Al-Maktoum",
                PendingFirst = "Zayed",
                PendingLast = "Mansoor"
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Code = "APEX",
                SuperAdminId = DevSeedConstants.ApexSuperAdminId,
                PendingAdminId = DevSeedConstants.ApexPendingAdminId,
                AdminEmail = "apex.admin@scripe-dev.local",
                PendingEmail = "apex.assistant@scripe-dev.local",
                AdminFirst = "Sarah",
                AdminLast = "Connor",
                PendingFirst = "Michael",
                PendingLast = "Phelps"
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Code = "COMMUNITY",
                SuperAdminId = DevSeedConstants.CommunitySuperAdminId,
                PendingAdminId = DevSeedConstants.CommunityPendingAdminId,
                AdminEmail = "community.admin@scripe-dev.local",
                PendingEmail = "community.assistant@scripe-dev.local",
                AdminFirst = "Youssef",
                AdminLast = "Nasser",
                PendingFirst = "Mona",
                PendingLast = "Ibrahim"
            }
        };

        foreach (var tc in tenantConfigs)
        {
            // ── 1. TenantPermission Pool ──
            var tenantEligiblePerms = allPermissions
                .Where(p => !p.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var existingTenantPermIds = await context.TenantPermissions
                .IgnoreQueryFilters()
                .Where(tp => tp.TenantId == tc.TenantId)
                .Select(tp => tp.PermissionId)
                .ToListAsync(ct);
            var existingTenantPermSet = existingTenantPermIds.ToHashSet();

            var missingTenantPerms = tenantEligiblePerms
                .Where(p => !existingTenantPermSet.Contains(p.Id))
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .Select(p => new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    PermissionId = p.Id,
                    AssignedBy = DevSeedConstants.PlatformSuperAdminId,
                    AssignedAt = DateTime.UtcNow.AddMonths(-10)
                })
                .ToList();

            if (missingTenantPerms.Count > 0)
            {
                await context.TenantPermissions.AddRangeAsync(missingTenantPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            // ── 2. Roles for Tenant ──
            var superRoleCode = $"T_{tc.Code}_SA";
            var superRole = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == superRoleCode && r.TenantId == tc.TenantId, ct);
            if (superRole == null)
            {
                superRole = new Role
                {
                    Id = Guid.NewGuid(),
                    NameEn = $"Super Admin - {tc.Code}",
                    NameAr = $"المدير الأعلى - {tc.Code}",
                    Code = superRoleCode,
                    DescriptionEn = "Full operational control within tenant",
                    DescriptionAr = "صلاحيات الإدارة الكاملة للمستأجر",
                    TenantId = tc.TenantId,
                    IsSystem = false,
                    IsTenantSuperAdmin = true,
                    IsDeletable = false,
                    IsActive = true,
                    Priority = 0,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                };
                await context.Roles.AddAsync(superRole, ct);
                await context.SaveChangesAsync(ct);
            }

            // Assign all tenant-eligible permissions to Tenant Super Admin role (idempotently)
            var existingSuperRolePermIds = await context.RolePermissions
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == superRole.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(ct);
            var existingSuperRolePermSet = existingSuperRolePermIds.ToHashSet();

            var missingSuperRolePerms = tenantEligiblePerms
                .Where(p => !existingSuperRolePermSet.Contains(p.Id))
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = superRole.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                })
                .ToList();

            if (missingSuperRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingSuperRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            var venueMgrCode = $"T_{tc.Code}_VM";
            var venueMgrRole = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == venueMgrCode && r.TenantId == tc.TenantId, ct);
            if (venueMgrRole == null)
            {
                venueMgrRole = new Role
                {
                    Id = Guid.NewGuid(),
                    NameEn = $"Venue Manager - {tc.Code}",
                    NameAr = $"مدير المنشآت والملاعب - {tc.Code}",
                    Code = venueMgrCode,
                    DescriptionEn = "Responsible for facilities, pitches, and schedule allocations",
                    DescriptionAr = "مسؤول عن إدارة الملاعب والمنشآت وتأكيد الحجوزات",
                    TenantId = tc.TenantId,
                    IsSystem = false,
                    IsDeletable = true,
                    IsActive = true,
                    Priority = 100,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.Roles.AddAsync(venueMgrRole, ct);
                await context.SaveChangesAsync(ct);
            }

            // Assign relevant venue/scheduling permissions (idempotently)
            var venuePermCandidates = tenantEligiblePerms
                .Where(p => p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                         || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                         || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                         || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .ToList();

            var existingVenueRolePermIds = await context.RolePermissions
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == venueMgrRole.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(ct);
            var existingVenueRolePermSet = existingVenueRolePermIds.ToHashSet();

            var missingVenueRolePerms = venuePermCandidates
                .Where(p => !existingVenueRolePermSet.Contains(p.Id))
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = venueMgrRole.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                })
                .ToList();

            if (missingVenueRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingVenueRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            // ── 3. Admins for Tenant ──
            // 1. ACTIVATED Super Admin
            var existingSuperAdmin = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
                a => a.Id == tc.SuperAdminId || a.Username == $"{tc.Code.ToLower()}admin" || (a.TenantId == tc.TenantId && a.Email == tc.AdminEmail), ct);
            Guid actualSuperAdminId;
            if (existingSuperAdmin == null)
            {
                var admin = new Admin
                {
                    Id = tc.SuperAdminId,
                    Username = $"{tc.Code.ToLower()}admin",
                    Email = tc.AdminEmail,
                    FirstName = tc.AdminFirst,
                    LastName = tc.AdminLast,
                    PhoneNumber = "+201011112222",
                    PasswordHash = hashedPassword,
                    TenantId = tc.TenantId,
                    IsSuperAdmin = false,
                    IsProtected = true,
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 0,
                    LastLoginAt = DateTime.UtcNow.AddHours(-3),
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                };
                await context.Admins.AddAsync(admin, ct);
                await context.SaveChangesAsync(ct);
                actualSuperAdminId = admin.Id;

                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = admin.Id,
                    RoleId = superRole.Id,
                    TenantId = tc.TenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = admin.CreatedAt
                }, ct);
                await context.SaveChangesAsync(ct);

                logger.LogInformation("Seeded Activated Tenant Admin: {Email} for {Code} with password 'P@ssw0rd'", tc.AdminEmail, tc.Code);
            }
            else
            {
                existingSuperAdmin.PasswordHash = hashedPassword;
                existingSuperAdmin.IsActive = true;
                existingSuperAdmin.IsAccountActivated = true;
                actualSuperAdminId = existingSuperAdmin.Id;
                await context.SaveChangesAsync(ct);

                if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == actualSuperAdminId && ar.RoleId == superRole.Id, ct))
                {
                    await context.AdminRoles.AddAsync(new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = actualSuperAdminId,
                        RoleId = superRole.Id,
                        TenantId = tc.TenantId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-10)
                    }, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            // 2. UNACTIVATED / PENDING SETUP Admin (for testing activation & invite resend)
            var existingPending = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
                a => a.Id == tc.PendingAdminId || a.Username == $"{tc.Code.ToLower()}assistant" || (a.TenantId == tc.TenantId && a.Email == tc.PendingEmail), ct);
            if (existingPending == null)
            {
                var pendingAdmin = new Admin
                {
                    Id = tc.PendingAdminId,
                    Username = $"{tc.Code.ToLower()}assistant",
                    Email = tc.PendingEmail,
                    FirstName = tc.PendingFirst,
                    LastName = tc.PendingLast,
                    PhoneNumber = "+201099998888",
                    PasswordHash = hashedPassword,
                    TenantId = tc.TenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = false,
                    IsAccountActivated = false,
                    MustChangePassword = true,
                    AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456",
                    AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7),
                    FailedLoginAttempts = 0,
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                };
                await context.Admins.AddAsync(pendingAdmin, ct);
                await context.SaveChangesAsync(ct);

                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = pendingAdmin.Id,
                    RoleId = venueMgrRole.Id,
                    TenantId = tc.TenantId,
                    InheritToChildren = false,
                    IsActive = true,
                    CreatedAt = pendingAdmin.CreatedAt
                }, ct);
                await context.SaveChangesAsync(ct);

                logger.LogInformation("Seeded Pending/Inactive Admin: {Email} for {Code} (Awaiting account setup/invite)", tc.PendingEmail, tc.Code);
            }
            else
            {
                existingPending.PasswordHash = hashedPassword;
                existingPending.IsActive = false;
                existingPending.IsAccountActivated = false;
                existingPending.MustChangePassword = true;
                existingPending.AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456";
                existingPending.AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7);
                await context.SaveChangesAsync(ct);

                if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == existingPending.Id && ar.RoleId == venueMgrRole.Id, ct))
                {
                    await context.AdminRoles.AddAsync(new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = existingPending.Id,
                        RoleId = venueMgrRole.Id,
                        TenantId = tc.TenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-9)
                    }, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            // ── 4. Tenant User Groups ──
            var groupDefs = new[]
            {
                new { Code = $"GRP_{tc.Code}_COACH", NameEn = "Academy Coaches & Technical Staff", NameAr = "الجهاز الفني والمدربين", DescEn = "Head coaches, academy trainers, and trial evaluators", DescAr = "مدربو الأكاديمية وأخصائيو التقييم الفني" },
                new { Code = $"GRP_{tc.Code}_OPS", NameEn = "Facility & Operations Squad", NameAr = "فريق إدارة العمليات والتشغيل", DescEn = "Pitch supervisors, lighting and turf maintenance staff", DescAr = "مشرفو الملاعب وفريق صيانة العشب والإضاءة" },
                new { Code = $"GRP_{tc.Code}_MED", NameEn = "Sports Medicine & Performance Team", NameAr = "الفريق الطبي والعلاج الطبيعي", DescEn = "Physiotherapists, sports nutritionists, and injury recovery team", DescAr = "أخصائيو العلاج الطبيعي والتغذية والتأهيل الرياضي" }
            };

            foreach (var gd in groupDefs)
            {
                var grp = await context.UserGroups.IgnoreQueryFilters().FirstOrDefaultAsync(g => g.Code == gd.Code && g.TenantId == tc.TenantId, ct);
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
                        CreatedAt = DateTime.UtcNow.AddMonths(-8)
                    };
                    await context.UserGroups.AddAsync(grp, ct);
                    await context.SaveChangesAsync(ct);
                }

                if (!await context.AdminUserGroups.IgnoreQueryFilters().AnyAsync(aug => aug.AdminId == actualSuperAdminId && aug.UserGroupId == grp.Id, ct))
                {
                    await context.AdminUserGroups.AddAsync(new AdminUserGroup
                    {
                        Id = Guid.NewGuid(),
                        AdminId = actualSuperAdminId,
                        UserGroupId = grp.Id
                    }, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            // ── 5. Enterprise Departmental Role Personas (Segregation of Duties) ──
            await SeedDepartmentalPersonasForTenantAsync(context, tc.TenantId, tc.Code, hashedPassword, tenantEligiblePerms, logger, ct);
        }
    }

    private sealed record DepartmentalPersona(
        Guid AdminId,
        Guid RoleId,
        string RoleSuffix,
        string RoleNameEn,
        string RoleNameAr,
        string RoleDescEn,
        string RoleDescAr,
        string Username,
        string Email,
        string FirstName,
        string LastName,
        string PhoneNumber,
        Func<Permission, bool> PermissionSelector,
        bool IsSuspended = false
    );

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

        // 1. Booking & Venue Operations Coordinator (All 4 operational tenants)
        var bookingIds = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlyBookingCoordinatorAdminId, DevSeedConstants.AhlyBookingCoordinatorRoleId, "Tamer", "Hosny", "+201011113331"),
            "CITY" => (DevSeedConstants.CityBookingCoordinatorAdminId, DevSeedConstants.CityBookingCoordinatorRoleId, "Jack", "Grealish", "+447911122201"),
            "FALCON" => (DevSeedConstants.FalconBookingCoordinatorAdminId, DevSeedConstants.FalconBookingCoordinatorRoleId, "Tariq", "Mansour", "+971501112201"),
            "APEX" => (DevSeedConstants.ApexBookingCoordinatorAdminId, DevSeedConstants.ApexBookingCoordinatorRoleId, "Liam", "Miller", "+15125550101"),
            _ => default
        };

        if (bookingIds != default)
        {
            personas.Add(new DepartmentalPersona(
                bookingIds.Item1,
                bookingIds.Item2,
                "BOOKING",
                "Booking & Venue Coordinator",
                "منسق الحجوزات والملاعب",
                "Schedules facilities, manages booking lifecycle, and views contact directory without financial authority",
                "تنسيق الملاعب والحجوزات وإدارة الجداول ودليل الاتصال بدون صلاحيات مالية",
                $"{tenantCode.ToLower()}booking",
                $"{tenantCode.ToLower()}.booking@scripe-dev.local",
                bookingIds.Item3,
                bookingIds.Item4,
                bookingIds.Item5,
                p => ((p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("booking", StringComparison.OrdinalIgnoreCase))
                    && !p.Action.Equals("delete", StringComparison.OrdinalIgnoreCase))
                    || ((p.Resource == "parties" || p.Resource == "contact-points" || p.Resource == "party-people" || p.Resource == "party-organizations")
                        && (p.Action == "view" || p.Action == "create" || p.Action == "update"))
            ));
        }

        // 2. Finance & Billing Officer (All 4 operational tenants)
        var financeIds = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlyFinanceOfficerAdminId, DevSeedConstants.AhlyFinanceOfficerRoleId, "Sherif", "Ikrami", "+201011113332"),
            "CITY" => (DevSeedConstants.CityFinanceOfficerAdminId, DevSeedConstants.CityFinanceOfficerRoleId, "Kevin", "DeBruyne", "+447911122202"),
            "FALCON" => (DevSeedConstants.FalconFinanceOfficerAdminId, DevSeedConstants.FalconFinanceOfficerRoleId, "Saeed", "Al-Ghaithi", "+971501112202"),
            "APEX" => (DevSeedConstants.ApexFinanceOfficerAdminId, DevSeedConstants.ApexFinanceOfficerRoleId, "Chloe", "Davis", "+15125550102"),
            _ => default
        };

        if (financeIds != default)
        {
            personas.Add(new DepartmentalPersona(
                financeIds.Item1,
                financeIds.Item2,
                "FINANCE",
                "Finance & Billing Officer",
                "مسؤول الحسابات والمالية",
                "Manages receivables, payment entries, invoices, and catalog pricing without facility mutations",
                "إدارة المستحقات وسندات القبض والفواتير وعروض الأسعار دون تعديل المنشآت",
                $"{tenantCode.ToLower()}finance",
                $"{tenantCode.ToLower()}.finance@scripe-dev.local",
                financeIds.Item3,
                financeIds.Item4,
                financeIds.Item5,
                p => p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                  || p.Resource.StartsWith("catalog-pricing.", StringComparison.OrdinalIgnoreCase)
                  || p.Resource == "invoices"
                  || p.Resource == "transactions"
                  || ((p.Resource == "parties" || p.Resource == "party-organizations" || p.Resource == "contact-points") && p.Action == "view")
            ));
        }

        // 3. Front Desk Receptionist (AHLY & FALCON)
        var frontDeskIds = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlyFrontDeskAdminId, DevSeedConstants.AhlyFrontDeskRoleId, "Mariam", "Nour", "+201011113333"),
            "FALCON" => (DevSeedConstants.FalconFrontDeskAdminId, DevSeedConstants.FalconFrontDeskRoleId, "Fatima", "Al-Zahra", "+971501112203"),
            _ => default
        };

        if (frontDeskIds != default)
        {
            personas.Add(new DepartmentalPersona(
                frontDeskIds.Item1,
                frontDeskIds.Item2,
                "FRONT_DESK",
                "Front Desk Receptionist",
                "موظف الاستقبال وخدمة العملاء",
                "Welcomes athletes, registers contacts, and processes daily check-ins without delete or refund authority",
                "استقبال الزوار واللاعبين وتسجيل جهات الاتصال وإجراءات الحضور اليومي دون صلاحيات الحذف أو الاسترداد",
                $"{tenantCode.ToLower()}reception",
                $"{tenantCode.ToLower()}.reception@scripe-dev.local",
                frontDeskIds.Item3,
                frontDeskIds.Item4,
                frontDeskIds.Item5,
                p => ((p.Resource == "parties" || p.Resource == "party-people" || p.Resource == "contact-points")
                        && (p.Action == "view" || p.Action == "create" || p.Action == "update"))
                  || (p.Resource == "venue-dashboard" && p.Action == "view")
                  || (p.Resource == "facilities" && p.Action == "view")
                  || (p.Resource == "reservations" && (p.Action == "view" || p.Action == "create" || p.Action == "checkin"))
            ));
        }

        // 4. Head Coach & Technical Evaluator (AHLY & CITY)
        var coachIds = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlyHeadCoachAdminId, DevSeedConstants.AhlyHeadCoachRoleId, "Hossam", "El-Badry", "+201011113334"),
            "CITY" => (DevSeedConstants.CityHeadCoachAdminId, DevSeedConstants.CityHeadCoachRoleId, "Pep", "Guardiola", "+447911122204"),
            _ => default
        };

        if (coachIds != default)
        {
            personas.Add(new DepartmentalPersona(
                coachIds.Item1,
                coachIds.Item2,
                "COACH",
                "Head Coach & Technical Evaluator",
                "المدير الفني ومدرب الأكاديمية",
                "Evaluates player competencies, manages guardian contacts, and checks training pitch availability",
                "تقييم المهارات الفنية للاعبين والاطلاع على بيانات أولياء الأمور وجداول تدريب الملاعب",
                $"{tenantCode.ToLower()}coach",
                $"{tenantCode.ToLower()}.coach@scripe-dev.local",
                coachIds.Item3,
                coachIds.Item4,
                coachIds.Item5,
                p => (p.Resource == "staff-members" && p.Action == "view")
                  || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                  || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                  || ((p.Resource == "parties" || p.Resource == "party-people") && (p.Action == "view" || p.Action == "update"))
                  || p.Resource.Contains("relationship", StringComparison.OrdinalIgnoreCase)
                  || (p.Resource == "venue-dashboard" && p.Action == "view")
                  || (p.Resource == "facilities" && p.Action == "view")
                  || (p.Resource == "reservations" && p.Action == "view")
            ));
        }

        // 5. Data Protection & Compliance Officer (AHLY & FALCON)
        var complianceIds = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlyComplianceOfficerAdminId, DevSeedConstants.AhlyComplianceOfficerRoleId, "Nader", "Shawky", "+201011113335"),
            "FALCON" => (DevSeedConstants.FalconComplianceOfficerAdminId, DevSeedConstants.FalconComplianceOfficerRoleId, "Omar", "Al-Futtaim", "+971501112205"),
            _ => default
        };

        if (complianceIds != default)
        {
            personas.Add(new DepartmentalPersona(
                complianceIds.Item1,
                complianceIds.Item2,
                "DPO",
                "Data Protection & Compliance Officer",
                "مسؤول حماية البيانات والامتثال",
                "Audits data subject requests, consent logs, retention policies, and regulatory compliance",
                "مراجعة طلبات أصحاب البيانات وسجلات الموافقة وسياسات الاستبقاء وتقارير الامتثال",
                $"{tenantCode.ToLower()}compliance",
                $"{tenantCode.ToLower()}.compliance@scripe-dev.local",
                complianceIds.Item3,
                complianceIds.Item4,
                complianceIds.Item5,
                p => p.Resource.StartsWith("compliance_", StringComparison.OrdinalIgnoreCase)
                  || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                  || ((p.Resource == "parties" || p.Resource == "contact-points") && p.Action == "view")
            ));
        }

        // 6. Single-Page Read-Only Auditor (AHLY strictly)
        if (tenantCode == "AHLY")
        {
            personas.Add(new DepartmentalPersona(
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
                p => (p.Resource == "venue-dashboard" && p.Action == "view")
                  || (p.Resource == "parties" && p.Action == "view")
            ));
        }

        // Seed each persona role, role-permissions, admin, and admin-role
        foreach (var persona in personas)
        {
            var roleCode = $"T_{tenantCode}_{persona.RoleSuffix}";
            var role = await context.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Code == roleCode && r.TenantId == tenantId, ct);
            if (role == null)
            {
                role = new Role
                {
                    Id = persona.RoleId,
                    NameEn = $"{persona.RoleNameEn} - {tenantCode}",
                    NameAr = $"{persona.RoleNameAr} - {tenantCode}",
                    Code = roleCode,
                    DescriptionEn = persona.RoleDescEn,
                    DescriptionAr = persona.RoleDescAr,
                    TenantId = tenantId,
                    IsSystem = false,
                    IsDeletable = true,
                    IsActive = true,
                    Priority = 150,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.Roles.AddAsync(role, ct);
                await context.SaveChangesAsync(ct);
            }

            var eligible = tenantEligiblePerms.Where(persona.PermissionSelector).GroupBy(x => x.Id).Select(g => g.First()).ToList();
            var existingRolePermIds = await context.RolePermissions
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(ct);
            var existingPermSet = existingRolePermIds.ToHashSet();

            var missingPerms = eligible
                .Where(x => !existingPermSet.Contains(x.Id))
                .Select(x => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = x.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                })
                .ToList();

            if (missingPerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            var existingAdmin = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
                a => a.Id == persona.AdminId || a.Username == persona.Username || (a.TenantId == tenantId && a.Email == persona.Email), ct);

            Guid adminId;
            if (existingAdmin == null)
            {
                var admin = new Admin
                {
                    Id = persona.AdminId,
                    Username = persona.Username,
                    Email = persona.Email,
                    FirstName = persona.FirstName,
                    LastName = persona.LastName,
                    PhoneNumber = persona.PhoneNumber,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 0,
                    LastLoginAt = DateTime.UtcNow.AddHours(-12),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.Admins.AddAsync(admin, ct);
                await context.SaveChangesAsync(ct);
                adminId = admin.Id;
                logger.LogInformation("Seeded Departmental Persona: {Email} ({RoleName}) with password 'P@ssw0rd'", persona.Email, persona.RoleNameEn);
            }
            else
            {
                existingAdmin.PasswordHash = hashedPassword;
                existingAdmin.IsActive = true;
                existingAdmin.IsAccountActivated = true;
                existingAdmin.FailedLoginAttempts = 0;
                await context.SaveChangesAsync(ct);
                adminId = existingAdmin.Id;
            }

            if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == role.Id, ct))
            {
                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = role.Id,
                    TenantId = tenantId,
                    InheritToChildren = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                }, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // 7. Suspended Staff Account (Security lockout & deactivation testing)
        var suspendedInfo = tenantCode switch
        {
            "AHLY" => (DevSeedConstants.AhlySuspendedAdminId, "Mostafa", "Fathy", "+201088887771", DevSeedConstants.AhlyBookingCoordinatorRoleId),
            "CITY" => (DevSeedConstants.CitySuspendedAdminId, "Phil", "Jones", "+447911122233", DevSeedConstants.CityBookingCoordinatorRoleId),
            "FALCON" => (DevSeedConstants.FalconSuspendedAdminId, "Khalid", "Al-Qasimi", "+971501112233", DevSeedConstants.FalconBookingCoordinatorRoleId),
            _ => default
        };

        if (suspendedInfo != default)
        {
            var suspUsername = $"{tenantCode.ToLower()}suspended";
            var suspEmail = $"{tenantCode.ToLower()}.suspended@scripe-dev.local";

            var existingSusp = await context.Admins.IgnoreQueryFilters().FirstOrDefaultAsync(
                a => a.Id == suspendedInfo.Item1 || a.Username == suspUsername || (a.TenantId == tenantId && a.Email == suspEmail), ct);

            Guid suspAdminId;
            if (existingSusp == null)
            {
                var suspAdmin = new Admin
                {
                    Id = suspendedInfo.Item1,
                    Username = suspUsername,
                    Email = suspEmail,
                    FirstName = suspendedInfo.Item2,
                    LastName = suspendedInfo.Item3,
                    PhoneNumber = suspendedInfo.Item4,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = false,
                    IsAccountActivated = false,
                    FailedLoginAttempts = 5,
                    LockoutEnd = DateTime.UtcNow.AddYears(1),
                    DeactivationReason = "Administrative Security Hold",
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
                };
                await context.Admins.AddAsync(suspAdmin, ct);
                await context.SaveChangesAsync(ct);
                suspAdminId = suspAdmin.Id;
                logger.LogInformation("Seeded Suspended Staff Account: {Email} (Deactivated, Locked Out)", suspEmail);
            }
            else
            {
                existingSusp.PasswordHash = hashedPassword;
                existingSusp.IsActive = false;
                existingSusp.IsAccountActivated = false;
                existingSusp.FailedLoginAttempts = 5;
                existingSusp.LockoutEnd = DateTime.UtcNow.AddYears(1);
                existingSusp.DeactivationReason = "Administrative Security Hold";
                await context.SaveChangesAsync(ct);
                suspAdminId = existingSusp.Id;
            }

            if (!await context.AdminRoles.IgnoreQueryFilters().AnyAsync(ar => ar.AdminId == suspAdminId && ar.RoleId == suspendedInfo.Item5, ct))
            {
                await context.AdminRoles.AddAsync(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = suspAdminId,
                    RoleId = suspendedInfo.Item5,
                    TenantId = tenantId,
                    InheritToChildren = false,
                    IsActive = false,
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
                }, ct);
                await context.SaveChangesAsync(ct);
            }
        }
    }

    private static async Task SeedEndUsersAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var usersToSeed = new[]
        {
            new
            {
                Id = DevSeedConstants.AthleteOmarPartyId,
                Username = "omar.athlete",
                Email = "omar.farouk@ahly-dev.local",
                FirstName = "Omar",
                LastName = "Farouk",
                MiddleName = (string?)"Hassan",
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-17),
                PhoneNumber = "+201000000003",
                TenantId = DevSeedConstants.AhlyTenantId
            },
            new
            {
                Id = DevSeedConstants.ParentFaroukPartyId,
                Username = "farouk.parent",
                Email = "farouk.parent@dev.local",
                FirstName = "Farouk",
                LastName = "Abdel-Rahman",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-48),
                PhoneNumber = "+201000000005",
                TenantId = DevSeedConstants.AhlyTenantId
            },
            new
            {
                Id = DevSeedConstants.PhysioSarahPartyId,
                Username = "sarah.physio",
                Email = "sarah.physio@falcon-dev.local",
                FirstName = "Sarah",
                LastName = "Mansour",
                MiddleName = (string?)"Ahmed",
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-34),
                PhoneNumber = "+971501112233",
                TenantId = DevSeedConstants.FalconTenantId
            },
            new
            {
                Id = DevSeedConstants.CoachTarekPartyId,
                Username = "tarek.coach",
                Email = "tarek.coach@ahly-dev.local",
                FirstName = "Tarek",
                LastName = "Nour",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-42),
                PhoneNumber = "+201000000001",
                TenantId = DevSeedConstants.AhlyTenantId
            },
            new
            {
                Id = DevSeedConstants.CoachKarimPartyId,
                Username = "karim.coach",
                Email = "karim.coach@falcon-dev.local",
                FirstName = "Karim",
                LastName = "Zaki",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-29),
                PhoneNumber = "+971502223344",
                TenantId = DevSeedConstants.FalconTenantId
            }
        };

        foreach (var u in usersToSeed)
        {
            var existing = await context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == u.Id || x.Username == u.Username, ct);
            if (existing == null)
            {
                var newUser = new User
                {
                    Id = u.Id,
                    Username = u.Username,
                    Email = u.Email,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    MiddleName = u.MiddleName,
                    BirthDate = u.BirthDate,
                    PhoneNumber = u.PhoneNumber,
                    PasswordHash = hashedPassword,
                    TenantId = u.TenantId,
                    IsEmailVerified = true,
                    IsPhoneVerified = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                };
                await context.Users.AddAsync(newUser, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Seeded End User: {Username} ({Email}) for Tenant {TenantId}", u.Username, u.Email, u.TenantId);
            }
            else
            {
                existing.PasswordHash = hashedPassword;
                existing.IsEmailVerified = true;
                existing.IsPhoneVerified = true;
                existing.TenantId = u.TenantId;
                await context.SaveChangesAsync(ct);
            }
        }
    }

    private static async Task SeedAuditLogsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.AuditLogs.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var sampleLogs = new List<AuditLog>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EventType = AuditEventTypes.Login,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/login",
                EntityType = "Admin",
                UserId = DevSeedConstants.PlatformSuperAdminId,
                Username = "superadmin",
                IsAdmin = true,
                IpAddress = "192.168.1.100",
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SCRIPE-Web/2.4",
                StatusCode = 200,
                DurationMs = 38,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddHours(-2),
                ModuleTag = "Identity"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Login,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/login",
                EntityType = "Admin",
                UserId = DevSeedConstants.AhlySuperAdminId,
                Username = "ahly.admin",
                IsAdmin = true,
                IpAddress = "197.38.12.4",
                UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) SCRIPE-Web/2.4",
                StatusCode = 200,
                DurationMs = 45,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddHours(-4),
                ModuleTag = "Identity"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/venues/facilities",
                EntityType = "Facility",
                EntityId = DevSeedConstants.AhlyMainFacilityId.ToString(),
                UserId = DevSeedConstants.AhlySuperAdminId,
                Username = "ahly.admin",
                IsAdmin = true,
                IpAddress = "197.38.12.4",
                StatusCode = 201,
                DurationMs = 112,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-5),
                ModuleTag = "Venue"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Update,
                HttpMethod = "PUT",
                Endpoint = "/api/v1/party-people/" + DevSeedConstants.AthleteOmarPartyId,
                EntityType = "Person",
                EntityId = DevSeedConstants.AthleteOmarPartyId.ToString(),
                UserId = DevSeedConstants.AhlySuperAdminId,
                Username = "ahly.admin",
                IsAdmin = true,
                IpAddress = "197.38.12.4",
                StatusCode = 200,
                DurationMs = 64,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-3),
                ModuleTag = "PartyKernel"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/entitlements/user-subscriptions",
                EntityType = "UserSubscription",
                UserId = DevSeedConstants.AhlySuperAdminId,
                Username = "ahly.admin",
                IsAdmin = true,
                IpAddress = "197.38.12.4",
                StatusCode = 201,
                DurationMs = 89,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-2),
                ModuleTag = "Entitlements"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/venues/reservations",
                EntityType = "Reservation",
                UserId = DevSeedConstants.FalconSuperAdminId,
                Username = "falcon.admin",
                IsAdmin = true,
                IpAddress = "86.98.112.50",
                StatusCode = 201,
                DurationMs = 95,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-1),
                ModuleTag = "Venue"
            }
        };

        await context.AuditLogs.AddRangeAsync(sampleLogs, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} system audit log records", sampleLogs.Count);
    }

    private static async Task SeedIdentityProvidersAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var providers = new[]
        {
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "google",
                Name = "Google Workspace SSO",
                Protocol = "oidc",
                TenantId = null,
                Authority = "https://accounts.google.com",
                ClientId = "scripe-dev-google-sso.apps.googleusercontent.com",
                ClientSecretEncrypted = "dev_encrypted_gsuite_secret_dummy",
                Scopes = "openid profile email",
                EnabledForAdmins = true,
                EnabledForUsers = true,
                ButtonColor = "#4285F4",
                ButtonLabel = "Sign in with Google",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "microsoft",
                Name = "Microsoft Entra ID",
                Protocol = "oidc",
                TenantId = null,
                Authority = "https://login.microsoftonline.com/common/v2.0",
                ClientId = "scripe-dev-azure-ad-client-id",
                ClientSecretEncrypted = "dev_encrypted_azure_ad_secret_dummy",
                Scopes = "openid profile email",
                EnabledForAdmins = true,
                EnabledForUsers = true,
                ButtonColor = "#00A4EF",
                ButtonLabel = "Sign in with Microsoft",
                DisplayOrder = 2,
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new IdentityProvider
            {
                Id = Guid.NewGuid(),
                Slug = "ahly-okta",
                Name = "Al Ahly SC Enterprise SSO",
                Protocol = "oidc",
                TenantId = DevSeedConstants.AhlyTenantId,
                Authority = "https://ahlyclub.okta.com/oauth2/default",
                ClientId = "ahly-prod-okta-client-id",
                ClientSecretEncrypted = "dev_encrypted_okta_secret_dummy",
                Scopes = "openid profile email groups",
                EnabledForAdmins = true,
                EnabledForUsers = false,
                ButtonColor = "#D32F2F",
                ButtonLabel = "Sign in with Ahly Corporate ID",
                DisplayOrder = 3,
                CreatedAt = DateTime.UtcNow.AddMonths(-4)
            }
        };

        foreach (var p in providers)
        {
            if (!await context.IdentityProviders.IgnoreQueryFilters().AnyAsync(x => x.Slug == p.Slug && x.TenantId == p.TenantId, ct))
            {
                await context.IdentityProviders.AddAsync(p, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Seeded IdentityProvider: {Name} ({Slug})", p.Name, p.Slug);
            }
        }
    }

    private static async Task SeedOAuthApplicationsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var apps = new[]
        {
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "SCRIPE Coach Mobile App",
                ClientId = "scripe-coach-mobile",
                ClientType = "public",
                RedirectUrisJson = "[\"scripe-coach://oauth/callback\"]",
                PostLogoutRedirectUrisJson = "[\"scripe-coach://oauth/logout\"]",
                AllowedScopes = "openid profile email offline_access roles",
                AllowedGrantTypes = "authorization_code refresh_token",
                Protocol = "oidc",
                TenantId = null,
                RequireConsent = false,
                RequirePkce = true,
                Description = "Official native mobile client for coaches and pitch-side evaluators.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "SCRIPE Athlete & Parent Portal",
                ClientId = "scripe-athlete-portal",
                ClientType = "public",
                RedirectUrisJson = "[\"http://localhost:3000/auth/callback\",\"https://portal.scripe.local/auth/callback\"]",
                PostLogoutRedirectUrisJson = "[\"http://localhost:3000/auth/logout\"]",
                AllowedScopes = "openid profile email offline_access",
                AllowedGrantTypes = "authorization_code refresh_token",
                Protocol = "oidc",
                TenantId = null,
                RequireConsent = false,
                RequirePkce = true,
                Description = "Web portal for registered athletes to inspect schedules and manage enrollments.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "Al Ahly Turnstile Access Gate SDK",
                ClientId = "ahly-turnstile-sdk",
                ClientSecretHash = "dummy_bcrypt_hash_for_gate_sdk",
                ClientType = "confidential",
                RedirectUrisJson = "[]",
                PostLogoutRedirectUrisJson = "[]",
                AllowedScopes = "venue.access turnstile.verify",
                AllowedGrantTypes = "client_credentials",
                Protocol = "oidc",
                TenantId = DevSeedConstants.AhlyTenantId,
                RequireConsent = false,
                RequirePkce = false,
                Description = "Automated gate controller integration for Al Ahly training grounds.",
                CreatedAt = DateTime.UtcNow.AddMonths(-4)
            }
        };

        foreach (var app in apps)
        {
            if (!await context.OAuthApplications.IgnoreQueryFilters().AnyAsync(x => x.ClientId == app.ClientId && x.TenantId == app.TenantId, ct))
            {
                await context.OAuthApplications.AddAsync(app, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("Seeded OAuthApplication: {DisplayName} ({ClientId})", app.DisplayName, app.ClientId);
            }
        }
    }
}

