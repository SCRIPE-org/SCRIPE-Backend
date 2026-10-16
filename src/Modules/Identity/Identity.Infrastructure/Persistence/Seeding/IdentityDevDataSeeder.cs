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

        logger.LogInformation("Identity dev test data seeding completed successfully ✅");
    }

    private static async Task SeedPlatformAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSuper = await context.Admins.FirstOrDefaultAsync(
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

        var existingOps = await context.Admins.FirstOrDefaultAsync(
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

        var existingAuditor = await context.Admins.FirstOrDefaultAsync(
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

        await context.SaveChangesAsync(ct);

        // Platform Roles
        var superAdminRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);
        if (superAdminRole != null)
        {
            if (!await context.AdminRoles.AnyAsync(ar => ar.AdminId == superAdminId && ar.RoleId == superAdminRole.Id, ct))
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

            if (!await context.AdminRoles.AnyAsync(ar => ar.AdminId == opsAdminId && ar.RoleId == superAdminRole.Id, ct))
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

        var defaultRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);
        if (defaultRole != null)
        {
            if (!await context.AdminRoles.AnyAsync(ar => ar.AdminId == auditorAdminId && ar.RoleId == defaultRole.Id, ct))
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

        // Platform User Groups
        var opsGroup = await context.UserGroups.FirstOrDefaultAsync(g => g.Code == "GLOBAL_OPS" && g.TenantId == null, ct);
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

        if (!await context.AdminUserGroups.AnyAsync(aug => aug.AdminId == opsAdminId && aug.UserGroupId == opsGroup.Id, ct))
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
            var existing = await context.Tenants.FirstOrDefaultAsync(t => t.Id == def.Id, ct);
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

                var settings = new TenantSettings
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

                logger.LogInformation("Seeded Tenant: {Name} [{Code}]", def.Name, def.Code);
            }
            else
            {
                existing.CountryCode = def.CountryCode;
                existing.TimeZone = def.Timezone;
                existing.EditionName = def.EditionName;

                var settings = await context.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == def.Id, ct);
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
                PendingAdminId = Guid.NewGuid(),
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
                PendingAdminId = Guid.NewGuid(),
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
                PendingAdminId = Guid.NewGuid(),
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
                .Where(tp => tp.TenantId == tc.TenantId)
                .Select(tp => tp.PermissionId)
                .ToListAsync(ct);

            var missingTenantPerms = tenantEligiblePerms
                .Where(p => !existingTenantPermIds.Contains(p.Id))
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
            var superRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == superRoleCode && r.TenantId == tc.TenantId, ct);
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

                // Assign all tenant-eligible permissions to Tenant Super Admin role
                var rolePerms = tenantEligiblePerms.Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = superRole.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10)
                });
                await context.RolePermissions.AddRangeAsync(rolePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            var venueMgrCode = $"T_{tc.Code}_VM";
            var venueMgrRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == venueMgrCode && r.TenantId == tc.TenantId, ct);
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

                // Assign relevant venue/scheduling permissions
                var venuePerms = tenantEligiblePerms
                    .Where(p => p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                             || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                             || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                             || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase))
                    .Select(p => new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = venueMgrRole.Id,
                        PermissionId = p.Id,
                        ScopeOverride = "own_tenant",
                        RestrictedFieldsJson = "[]",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-9)
                    });
                await context.RolePermissions.AddRangeAsync(venuePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            // ── 3. Admins for Tenant ──
            // 1. ACTIVATED Super Admin
            var existingSuperAdmin = await context.Admins.FirstOrDefaultAsync(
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

                if (!await context.AdminRoles.AnyAsync(ar => ar.AdminId == actualSuperAdminId && ar.RoleId == superRole.Id, ct))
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
            var existingPending = await context.Admins.FirstOrDefaultAsync(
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
                var grp = await context.UserGroups.FirstOrDefaultAsync(g => g.Code == gd.Code && g.TenantId == tc.TenantId, ct);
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

                if (!await context.AdminUserGroups.AnyAsync(aug => aug.AdminId == actualSuperAdminId && aug.UserGroupId == grp.Id, ct))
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
        }
    }
}
