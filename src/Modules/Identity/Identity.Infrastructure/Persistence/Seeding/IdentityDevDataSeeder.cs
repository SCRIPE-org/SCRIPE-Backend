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
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("IdentityDevDataSeeder");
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

        // ── 8. Sovereign Account World v3.0 Bounded Entities ─────────────────
        await SeedSovereignAccountWorldDataAsync(context, logger, ct);

        logger.LogInformation("Identity dev test data seeding completed successfully ✅");
    }

    private static async Task SeedPlatformAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSuper = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.Id == DevSeedConstants.PlatformSuperAdminId || a.Username == "superadmin",
                ct
            );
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
                CreatedAt = DateTime.UtcNow.AddMonths(-12),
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
            existingSuper.IsProtected = true;
            superAdminId = existingSuper.Id;
        }

        var existingOps = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.Id == DevSeedConstants.PlatformOpsAdminId || a.Username == "opsadmin",
                ct
            );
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
            existingOps.IsProtected = false;
            opsAdminId = existingOps.Id;
        }

        var existingAuditor = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.Id == DevSeedConstants.PlatformAuditorAdminId || a.Username == "auditor",
                ct
            );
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
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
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
            existingAuditor.IsProtected = false;
            auditorAdminId = existingAuditor.Id;
        }

        var existingSupport = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == DevSeedConstants.PlatformSupportAdminId
                    || a.Username == "platformsupport",
                ct
            );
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
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            };
            await context.Admins.AddAsync(supportAdmin, ct);
            supportAdminId = supportAdmin.Id;
            logger.LogInformation(
                "Seeded Platform Support Specialist (platform.support@scripe-dev.local)"
            );
        }
        else
        {
            existingSupport.PasswordHash = hashedPassword;
            existingSupport.IsActive = true;
            existingSupport.IsAccountActivated = true;
            existingSupport.IsProtected = false;
            supportAdminId = existingSupport.Id;
        }

        await context.SaveChangesAsync(ct);

        // Platform Roles
        var superAdminRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);
        if (superAdminRole != null)
        {
            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.AdminId == superAdminId && ar.RoleId == superAdminRole.Id,
                        ct
                    )
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = superAdminId,
                        RoleId = superAdminRole.Id,
                        TenantId = null,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.AdminId == opsAdminId && ar.RoleId == superAdminRole.Id, ct)
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = opsAdminId,
                        RoleId = superAdminRole.Id,
                        TenantId = null,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }
        }

        var defaultRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);
        if (defaultRole != null)
        {
            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.AdminId == auditorAdminId && ar.RoleId == defaultRole.Id, ct)
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = auditorAdminId,
                        RoleId = defaultRole.Id,
                        TenantId = null,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-3),
                    },
                    ct
                );
            }
        }

        // Platform Support Role (Read-only cross-tenant customer assistance and telemetry)
        var supportRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "PLATFORM_SUPPORT", ct);
        if (supportRole == null)
        {
            supportRole = new Role
            {
                Id = DevSeedConstants.PlatformSupportRoleId,
                NameEn = "Platform Support Specialist",
                NameAr = "أخصائي الدعم الفني للمنصة",
                Code = "PLATFORM_SUPPORT",
                DescriptionEn =
                    "Cross-tenant customer service and diagnostics with read-only access",
                DescriptionAr = "خدمة العملاء والدعم الفني للمستأجرين بصلاحيات قراءة فقط",
                TenantId = null,
                IsSystem = true,
                IsDeletable = false,
                IsActive = true,
                Priority = 200,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.Roles.AddAsync(supportRole, ct);
            await context.SaveChangesAsync(ct);

            var allPerms = await context.Permissions.AsNoTracking().ToListAsync(ct);
            var supportPermCandidates = allPerms
                .Where(p => p.Action == "view" || p.Action == "view_details")
                .Where(p =>
                    p.Resource == "admins"
                    || p.Resource == "tenants"
                    || p.Resource == "parties"
                    || p.Resource == "facilities"
                    || p.Resource == "reservations"
                    || p.Resource == "subscriptions"
                    || p.Resource == "invoices"
                    || p.Resource == "audit-logs"
                    || p.Resource == "compliance_dashboard"
                )
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .ToList();

            var supportRolePerms = supportPermCandidates
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = supportRole.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "global",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                })
                .ToList();

            if (supportRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(supportRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        if (
            !await context
                .AdminRoles.IgnoreQueryFilters()
                .AnyAsync(ar => ar.AdminId == supportAdminId && ar.RoleId == supportRole.Id, ct)
        )
        {
            await context.AdminRoles.AddAsync(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = supportAdminId,
                    RoleId = supportRole.Id,
                    TenantId = null,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-3),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        // Platform User Groups
        var opsGroup = await context
            .UserGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Code == "GLOBAL_OPS" && g.TenantId == null, ct);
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.UserGroups.AddAsync(opsGroup, ct);
            await context.SaveChangesAsync(ct);
        }

        if (
            !await context
                .AdminUserGroups.IgnoreQueryFilters()
                .AnyAsync(aug => aug.AdminId == opsAdminId && aug.UserGroupId == opsGroup.Id, ct)
        )
        {
            await context.AdminUserGroups.AddAsync(
                new AdminUserGroup
                {
                    Id = Guid.NewGuid(),
                    AdminId = opsAdminId,
                    UserGroupId = opsGroup.Id,
                },
                ct
            );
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
                LoginSubtitle = "Olympic Academy & Facility Operations OS",
                LogoUrl = "https://images.unsplash.com/photo-1541534741688-6078c6bfb5c5?w=200&h=200&fit=crop",
                FaviconUrl = "https://images.unsplash.com/photo-1541534741688-6078c6bfb5c5?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://alahlyclub.com/terms",
                PrivacyPolicyUrl = "https://alahlyclub.com/privacy",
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
                LoginSubtitle = "Elite Player Development & Pitch Booking",
                LogoUrl = "https://images.unsplash.com/photo-1574629810360-7efbbe195018?w=200&h=200&fit=crop",
                FaviconUrl = "https://images.unsplash.com/photo-1574629810360-7efbbe195018?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://cityfootball.com/terms",
                PrivacyPolicyUrl = "https://cityfootball.com/privacy",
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
                LoginSubtitle = "Premier Padel & Tennis Scheduling",
                LogoUrl = "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?w=200&h=200&fit=crop",
                FaviconUrl = "https://images.unsplash.com/photo-1554068865-24cecd4e34b8?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://desertfalcons.ae/terms",
                PrivacyPolicyUrl = "https://desertfalcons.ae/privacy",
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
                LoginSubtitle = "State-of-the-art Aquatics & Wellness",
                LogoUrl = "https://images.unsplash.com/photo-1519315901367-f34ff9154487?w=200&h=200&fit=crop",
                FaviconUrl = "https://images.unsplash.com/photo-1519315901367-f34ff9154487?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://apexcomplex.com/terms",
                PrivacyPolicyUrl = "https://apexcomplex.com/privacy",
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
                LoginSubtitle = "Empowering the Next Generation of Athletes",
                LogoUrl = "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?w=200&h=200&fit=crop",
                FaviconUrl = "https://images.unsplash.com/photo-1517649763962-0c623266ddc0?w=32&h=32&fit=crop",
                TermsOfServiceUrl = "https://communitysports.org/terms",
                PrivacyPolicyUrl = "https://communitysports.org/privacy",
            },
        };

        foreach (var def in tenantDefinitions)
        {
            var existing = await context
                .Tenants.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == def.Id, ct);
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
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

            var settings = await context
                .TenantSettings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.TenantId == def.Id, ct);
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
                    LogoUrl = def.LogoUrl,
                    FaviconUrl = def.FaviconUrl,
                    TermsOfServiceUrl = def.TermsOfServiceUrl,
                    PrivacyPolicyUrl = def.PrivacyPolicyUrl,
                    MaxAdmins = 50,
                    MaxRoles = 20,
                    PasswordMinLength = 8,
                    PasswordRequireUppercase = true,
                    PasswordRequireNumber = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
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
                settings.LogoUrl = def.LogoUrl;
                settings.FaviconUrl = def.FaviconUrl;
                settings.TermsOfServiceUrl = def.TermsOfServiceUrl;
                settings.PrivacyPolicyUrl = def.PrivacyPolicyUrl;
            }

            // ── Single Real Subdomain Mandate: {tenant_code}.admin.scripe.org ──
            var sub = def.Code.Trim().ToLowerInvariant();
            var realSubdomain = $"{sub}.admin.scripe.org";

            // Purge ANY non-canonical/dev/custom domains for this tenant
            var extraneousDomains = await context
                .TenantDomains.IgnoreQueryFilters()
                .Where(td => td.TenantId == def.Id && td.Domain != realSubdomain)
                .ToListAsync(ct);

            if (extraneousDomains.Count > 0)
            {
                context.TenantDomains.RemoveRange(extraneousDomains);
                logger.LogInformation(
                    "Purged {Count} non-standard domain(s) for tenant {Code}",
                    extraneousDomains.Count,
                    def.Code
                );
            }

            var existingDomain = await context
                .TenantDomains.IgnoreQueryFilters()
                .FirstOrDefaultAsync(td => td.TenantId == def.Id && td.Domain == realSubdomain, ct);

            if (existingDomain == null)
            {
                var tenantDomain = new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = def.Id,
                    Domain = realSubdomain,
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerificationToken = $"nxr_{Guid.NewGuid():N}",
                    VerifiedAt = DateTime.UtcNow.AddMonths(-9),
                    CreatedBy = DevSeedConstants.PlatformSuperAdminId,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.TenantDomains.AddAsync(tenantDomain, ct);
                logger.LogInformation(
                    "Seeded Tenant Subdomain: {Domain} for {Code} (Primary=true, Type=auto)",
                    realSubdomain,
                    def.Code
                );
            }
            else
            {
                existingDomain.Domain = realSubdomain;
                existingDomain.Type = "auto";
                existingDomain.IsPrimary = true;
                existingDomain.IsVerified = true;
                existingDomain.VerifiedAt ??= DateTime.UtcNow.AddMonths(-9);
                existingDomain.IsDeleted = false;
                existingDomain.DeletedAt = null;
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
                PendingLast = "Ashour",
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
                PendingLast = "Vance",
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
                PendingLast = "Mansoor",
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
                PendingLast = "Phelps",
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
                PendingLast = "Ibrahim",
            },
        };

        foreach (var tc in tenantConfigs)
        {
            // ── 1. TenantPermission Pool ──
            var tenantEligiblePerms = allPermissions
                .Where(p => !p.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var existingTenantPermIds = await context
                .TenantPermissions.IgnoreQueryFilters()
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
                    AssignedAt = DateTime.UtcNow.AddMonths(-10),
                })
                .ToList();

            if (missingTenantPerms.Count > 0)
            {
                await context.TenantPermissions.AddRangeAsync(missingTenantPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            // ── 2. Roles for Tenant ──
            var superRoleCode = $"T_{tc.Code}_SA";
            var superRole = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.Code == superRoleCode && r.TenantId == tc.TenantId, ct);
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.Roles.AddAsync(superRole, ct);
                await context.SaveChangesAsync(ct);
            }

            // Assign all tenant-eligible permissions to Tenant Super Admin role (idempotently)
            var existingSuperRolePermIds = await context
                .RolePermissions.IgnoreQueryFilters()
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                })
                .ToList();

            if (missingSuperRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingSuperRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            var venueMgrCode = $"T_{tc.Code}_VM";
            var venueMgrRole = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.Code == venueMgrCode && r.TenantId == tc.TenantId, ct);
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Roles.AddAsync(venueMgrRole, ct);
                await context.SaveChangesAsync(ct);
            }

            // Assign relevant venue/scheduling permissions (idempotently)
            var venuePermCandidates = tenantEligiblePerms
                .Where(p =>
                    p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                )
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .ToList();

            var existingVenueRolePermIds = await context
                .RolePermissions.IgnoreQueryFilters()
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                })
                .ToList();

            if (missingVenueRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingVenueRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }

            // ── 3. Admins for Tenant ──
            // 1. ACTIVATED Super Admin
            var existingSuperAdmin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == tc.SuperAdminId
                        || a.Username == $"{tc.Code.ToLower()}admin"
                        || (a.TenantId == tc.TenantId && a.Email == tc.AdminEmail),
                    ct
                );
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.Admins.AddAsync(admin, ct);
                await context.SaveChangesAsync(ct);
                actualSuperAdminId = admin.Id;

                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = admin.Id,
                        RoleId = superRole.Id,
                        TenantId = tc.TenantId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = admin.CreatedAt,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);

                logger.LogInformation(
                    "Seeded Activated Tenant Admin: {Email} for {Code} with password 'P@ssw0rd'",
                    tc.AdminEmail,
                    tc.Code
                );
            }
            else
            {
                existingSuperAdmin.PasswordHash = hashedPassword;
                existingSuperAdmin.IsActive = true;
                existingSuperAdmin.IsAccountActivated = true;
                existingSuperAdmin.IsProtected = true;
                actualSuperAdminId = existingSuperAdmin.Id;
                await context.SaveChangesAsync(ct);

                if (
                    !await context
                        .AdminRoles.IgnoreQueryFilters()
                        .AnyAsync(
                            ar => ar.AdminId == actualSuperAdminId && ar.RoleId == superRole.Id,
                            ct
                        )
                )
                {
                    await context.AdminRoles.AddAsync(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = actualSuperAdminId,
                            RoleId = superRole.Id,
                            TenantId = tc.TenantId,
                            InheritToChildren = true,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-10),
                        },
                        ct
                    );
                    await context.SaveChangesAsync(ct);
                }
            }

            // 2. UNACTIVATED / PENDING SETUP Admin (for testing activation & invite resend)
            var existingPending = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == tc.PendingAdminId
                        || a.Username == $"{tc.Code.ToLower()}assistant"
                        || (a.TenantId == tc.TenantId && a.Email == tc.PendingEmail),
                    ct
                );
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
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                };
                await context.Admins.AddAsync(pendingAdmin, ct);
                await context.SaveChangesAsync(ct);

                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = pendingAdmin.Id,
                        RoleId = venueMgrRole.Id,
                        TenantId = tc.TenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = pendingAdmin.CreatedAt,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);

                logger.LogInformation(
                    "Seeded Pending/Inactive Admin: {Email} for {Code} (Awaiting account setup/invite)",
                    tc.PendingEmail,
                    tc.Code
                );
            }
            else
            {
                existingPending.PasswordHash = hashedPassword;
                existingPending.IsActive = false;
                existingPending.IsAccountActivated = false;
                existingPending.IsProtected = false;
                existingPending.MustChangePassword = true;
                existingPending.AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456";
                existingPending.AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7);
                await context.SaveChangesAsync(ct);

                if (
                    !await context
                        .AdminRoles.IgnoreQueryFilters()
                        .AnyAsync(
                            ar => ar.AdminId == existingPending.Id && ar.RoleId == venueMgrRole.Id,
                            ct
                        )
                )
                {
                    await context.AdminRoles.AddAsync(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = existingPending.Id,
                            RoleId = venueMgrRole.Id,
                            TenantId = tc.TenantId,
                            InheritToChildren = false,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-9),
                        },
                        ct
                    );
                    await context.SaveChangesAsync(ct);
                }
            }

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
                        .AdminUserGroups.IgnoreQueryFilters()
                        .AnyAsync(
                            aug => aug.AdminId == actualSuperAdminId && aug.UserGroupId == grp.Id,
                            ct
                        )
                )
                {
                    await context.AdminUserGroups.AddAsync(
                        new AdminUserGroup
                        {
                            Id = Guid.NewGuid(),
                            AdminId = actualSuperAdminId,
                            UserGroupId = grp.Id,
                        },
                        ct
                    );
                    await context.SaveChangesAsync(ct);
                }
            }

            // ── 5. Enterprise Departmental Role Personas (Segregation of Duties) ──
            await SeedDepartmentalPersonasForTenantAsync(
                context,
                tc.TenantId,
                tc.Code,
                hashedPassword,
                tenantEligiblePerms,
                logger,
                ct
            );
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

        // 60 Specialized Departmental Roles across all SCRIPE modules
        var roleTemplates = new (
            string Suffix,
            string NameEn,
            string NameAr,
            string DescEn,
            string DescAr,
            Func<Permission, bool> Selector
        )[]
        {
            // Operations & Scheduling
            (
                "BOOKING",
                "Booking Coordinator",
                "منسق الحجوزات والملاعب",
                "Schedules facilities, manages booking lifecycle, and views contact directory",
                "تنسيق الملاعب والحجوزات وإدارة الجداول ودليل الاتصال",
                p =>
                    (
                        (
                            p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains(
                                "reservation",
                                StringComparison.OrdinalIgnoreCase
                            )
                            || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains("booking", StringComparison.OrdinalIgnoreCase)
                        ) && !p.Action.Equals("delete", StringComparison.OrdinalIgnoreCase)
                    )
                    || (
                        (
                            p.Resource == "parties"
                            || p.Resource == "contact-points"
                            || p.Resource == "party-people"
                            || p.Resource == "party-organizations"
                        ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
                    )
            ),
            (
                "PITCH_MGR",
                "Pitch & Grounds Supervisor",
                "مشرف الملاعب والعشب الرياضي",
                "Supervises pitch readiness, line marking, turf inspections, and operational blackouts",
                "الإشراف على جاهزية الملاعب وتخطيط الخطوط وفحص العشب وتعيين فترات الصيانة",
                p =>
                    p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "SCHEDULER",
                "Master Schedule Planner",
                "مخطط الجداول التشغيلية المعتمد",
                "Plans facility schedule allocations, holiday windows, and seasonal tournament slots",
                "تخطيط تخصيصات الملاعب وفترات العطلات ومواعيد البطولات الموسمية",
                p =>
                    p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("calendar", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "EQUIP_MGR",
                "Equipment Steward & Kit Manager",
                "مسؤول العهدة والمعدات الرياضية",
                "Tracks sports gear inventory, match balls, nets, and maintenance work orders",
                "تتبع مخزون المعدات والكرات وشباك الملاعب وأوامر عمل الصيانة",
                p =>
                    p.Resource.Contains("work-items", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("assets", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("inventory", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facilities", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "REFEREE_COORD",
                "Match Officials & Referee Coordinator",
                "منسق الحكام والمسؤولين الفنيين",
                "Assigns certified referees, pitch marshals, and timekeepers to tournament fixtures",
                "تعيين الحكام المعتمدين ومراقبي المباريات والميقاتيين لمباريات البطولات",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "staff-members" && p.Action == "view")
                    || (p.Resource == "party-people" && p.Action == "view")
            ),
            (
                "TOURNAMENT_DIR",
                "Tournament & Competition Director",
                "مدير البطولات والمسابقات الرياضية",
                "Manages championship draw brackets, league fixtures, and facility reservations",
                "إدارة جداول ومجموعات البطولات ومباريات الدوري وتخصيص الملاعب للفعاليات",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("calendar", StringComparison.OrdinalIgnoreCase)
            ),
            // Coaching & Academy
            (
                "HEAD_COACH",
                "Academy Head Coach & Technical Director",
                "المدير الفني ومدرب الأكاديمية",
                "Evaluates player competencies, manages guardian contacts, and checks training pitch availability",
                "تقييم المهارات الفنية للاعبين والاطلاع على بيانات أولياء الأمور وجداول تدريب الملاعب",
                p =>
                    (p.Resource == "staff-members" && p.Action == "view")
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "parties" || p.Resource == "party-people")
                        && (p.Action == "view" || p.Action == "update")
                    )
                    || p.Resource.Contains("relationship", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "venue-dashboard" && p.Action == "view")
                    || (p.Resource == "facilities" && p.Action == "view")
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "YOUTH_COACH",
                "Youth Academy Development Coach",
                "مدرب الفئات السنية والناشئين",
                "Conducts technical training drills, tracks youth skill progress, and liaises with parents",
                "تنفيذ تدريبات الناشئين وتتبع التطور المهاري والتواصل مع أولياء الأمور",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("relationship", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "party-people" && p.Action == "view")
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "FITNESS_COACH",
                "Strength & Conditioning Coach",
                "مدرب الإعداد البدني والأحمال",
                "Designs conditioning workouts, manages fitness gym areas, and oversees physical readiness",
                "تصميم برامج اللياقة البدنية وإدارة صالات الإعداد البدني ومتابعة الجاهزية",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "GOALKEEPER_COACH",
                "Goalkeeping Specialist Trainer",
                "مدرب حراس المرمى التخصصي",
                "Trains goalkeepers and evaluates specialized goalkeeping metrics",
                "تدريب حراس المرمى وتقييم المهارات التخصصية للحراسة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "PADEL_COACH",
                "Head Padel Professional",
                "كبير مدربي أكاديمية البادل",
                "Conducts padel coaching clinics, ratings assessments, and court clinic schedules",
                "تنظيم برامج تدريب البادل وتقييم المستويات وجداول التدريب في الملاعب",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "TENNIS_PRO",
                "Head Tennis Professional",
                "مدير أكاديمية التنس الأرضي",
                "Directs tennis coaching curriculum, junior squads, and private court lessons",
                "إدارة مناهج تدريب التنس والفرق العمرية والحصص التدريبية الخاصة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "SWIM_HEAD_COACH",
                "Aquatics Head Coach & Master Trainer",
                "كبير مدربي السباحة والألعاب المائية",
                "Plans squad lane allocations, swim stroke evaluations, and competition entries",
                "تخطيط مسارات تدريب السباحة وتقييم الأداء والمشاركة في بطولات السباحة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "SQUASH_PRO",
                "Squash Technical Director",
                "المدير الفني لأكاديمية الإسكواش",
                "Coordinates exhibition glass court clinics and competitive squash ladders",
                "تنظيم تدريبات الإسكواش بالملعب الزجاجي وجداول دوريات التحدي",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            // Front Desk & Guest Services
            (
                "FRONT_DESK",
                "Front Desk Receptionist Lead",
                "مسؤول الاستقبال وخدمة الأعضاء",
                "Welcomes athletes, registers contacts, and processes daily check-ins without delete authority",
                "استقبال الزوار واللاعبين وتسجيل جهات الاتصال وإجراءات الحضور اليومي",
                p =>
                    (
                        (
                            p.Resource == "parties"
                            || p.Resource == "party-people"
                            || p.Resource == "contact-points"
                        ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
                    )
                    || (p.Resource == "venue-dashboard" && p.Action == "view")
                    || (p.Resource == "facilities" && p.Action == "view")
                    || (
                        p.Resource == "reservations"
                        && (p.Action == "view" || p.Action == "create" || p.Action == "checkin")
                    )
            ),
            (
                "RECEPTION_AM",
                "Morning Desk Clerk",
                "موظف الاستقبال الصباحي",
                "Handles early morning check-ins and member arrivals",
                "استقبال التدريبات الصباحية والحضور المبكر للأعضاء",
                p =>
                    (p.Resource == "reservations" && (p.Action == "view" || p.Action == "checkin"))
                    || (
                        (p.Resource == "parties" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "RECEPTION_PM",
                "Evening Desk Clerk",
                "موظف الاستقبال المسائي",
                "Handles prime-time evening reservations and guest entries",
                "إدارة حجوزات الفترة المسائية وتسجيل دخول المشتركين",
                p =>
                    (p.Resource == "reservations" && (p.Action == "view" || p.Action == "checkin"))
                    || (
                        (p.Resource == "parties" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "MEMBERSHIP_DESK",
                "Member Concierge & Onboarding",
                "أخصائي شؤون العضويات والاشتراكات",
                "Registers new athlete profiles, parent details, and membership inquiries",
                "تسجيل ملفات الأعضاء واللاعبين الجدد واستفسارات الاشتراك",
                p =>
                    (
                        p.Resource == "parties"
                        || p.Resource == "party-people"
                        || p.Resource == "contact-points"
                    ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
            ),
            (
                "VIP_RELATIONS",
                "VIP & Executive Suite Liaison",
                "مسؤول العلاقات العامة وكبار الشخصيات",
                "Coordinates VIP lounge access, executive private matches, and member hospitality",
                "تنسيق ضيافة المنصات والمقصورات الرئيسية والحجوزات الخاصة لكبار الزوار",
                p =>
                    (
                        p.Resource == "parties"
                        || p.Resource == "party-people"
                        || p.Resource == "reservations"
                    )
                    && p.Action == "view"
            ),
            (
                "CUSTOMER_CARE",
                "Customer Experience & Grievance Officer",
                "أخصائي تجربة الأعضاء وحل الشكاوى",
                "Processes member feedback, rating reviews, and service resolution tickets",
                "متابعة مقترحات وشكاوى الأعضاء وتقييمات جودة الخدمات والملاعب",
                p =>
                    (p.Resource == "parties" || p.Resource == "contact-points")
                    && (p.Action == "view" || p.Action == "update")
            ),
            (
                "CALL_CENTER",
                "Booking Inquiries & Support Agent",
                "ممثل مركز الاتصال وخدمة الحجوزات",
                "Answers inbound phone booking queries, checks availability, and reserves slots",
                "الرد على استفسارات الحجوزات الهاتفية والتحقق من التوفر وحجز المواعيد",
                p =>
                    (p.Resource == "reservations" || p.Resource == "facilities")
                    && (p.Action == "view" || p.Action == "create")
            ),
            // Sports Medicine & Performance
            (
                "HEAD_PHYSIO",
                "Chief Physiotherapist",
                "رئيس قسم العلاج الطبيعي والتأهيل",
                "Oversees player medical assessments, rehabilitation schedules, and injury evaluations",
                "الإشراف على الفحوصات الطبية وبرامج التأهيل والإصابات الرياضية",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "staff-members" && p.Action == "view")
                    || (p.Resource == "party-people" && p.Action == "view")
            ),
            (
                "REHAB_SPEC",
                "Sports Rehabilitation Specialist",
                "أخصائي التأهيل الحركي والبدني",
                "Conducts injury rehabilitation sessions and mobility screening",
                "جلسات التأهيل الحركي والبدني بعد الإصابات الرياضية",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "party-people" && p.Action == "view")
            ),
            (
                "NUTRITIONIST",
                "Sports Nutrition & Wellness Advisor",
                "أخصائي التغذية الرياضية والصحة",
                "Designs nutritional plans and monitors athletic body composition",
                "إعداد الخطط الغذائية ومتابعة القياسات البدنية للاعبين",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "party-people" && p.Action == "view")
            ),
            (
                "SPORTS_PSYCH",
                "High Performance Mental Coach",
                "أخصائي الإعداد النفسي الرياضي",
                "Provides mental performance preparation, focus drills, and pressure management",
                "جلسات الإعداد النفسي ومهارات التركيز والتعامل مع ضغوط المباريات",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "party-people" && p.Action == "view")
            ),
            (
                "RECOVERY_SPEC",
                "Hydro & Cryotherapy Specialist",
                "أخصائي الاستشفاء والساونا والجاكوزي",
                "Manages ice baths, hydro-recovery pools, and athlete post-match recovery",
                "إدارة أحواض الاستشفاء والجاكوزي وغرف الساونا ومسارات التعافي العضلي",
                p =>
                    p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "DOPING_LIAISON",
                "Anti-Doping & Medical Compliance Officer",
                "مسؤول الامتثال الطبي ومكافحة المنشطات",
                "Ensures compliance with national sports anti-doping regulations and health filings",
                "متابعة معايير المنظمة الوطنية لمكافحة المنشطات والاشتراطات الصحية الرسمية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
            ),
            // Finance & Billing
            (
                "FINANCE",
                "Finance & Billing Officer",
                "مسؤول الحسابات والمالية",
                "Manages receivables, payment entries, invoices, and catalog pricing without facility mutations",
                "إدارة المستحقات وسندات القبض والفواتير وعروض الأسعار دون تعديل المنشآت",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.StartsWith("catalog-pricing.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
                    || (
                        (
                            p.Resource == "parties"
                            || p.Resource == "party-organizations"
                            || p.Resource == "contact-points"
                        )
                        && p.Action == "view"
                    )
            ),
            (
                "REVENUE_MGR",
                "Revenue & Accounts Receivable Manager",
                "مدير الإيرادات والمستحقات المالية",
                "Tracks cash flow, booking revenue reconciliation, and unallocated deposits",
                "متابعة التدفقات المالية وتسوية إيرادات الحجوزات والمدفوعات المعلقة",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
                    || p.Resource.StartsWith("catalog-pricing.", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "PAYROLL_OFFICER",
                "Staff Payroll & Compensation Officer",
                "مسؤول الرواتب ومستحقات الكوادر",
                "Calculates staff coaching hours, attendance, and monthly salary disbursement",
                "احتساب ساعات التدريب والبدلات وإعداد مسيرات الرواتب",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "staff-members"
                    || p.Resource == "transactions"
            ),
            (
                "BILLING_AUDITOR",
                "Invoicing & Billing Auditor",
                "مراجع الحسابات والفواتير",
                "Audits invoice line items, tax compliance, and refunds without write permissions",
                "تدقيق بنود الفواتير والضرائب والتسويات دون صلاحيات تعديل",
                p =>
                    (
                        p.Resource == "invoices"
                        || p.Resource == "transactions"
                        || p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    )
                    && p.Action == "view"
            ),
            (
                "TAX_ACCOUNTANT",
                "Tax & Statutory Compliance Accountant",
                "محاسب الضرائب والتقارير المالية القانونية",
                "Prepares VAT returns, electronic invoices, and tax deduction statements",
                "إعداد الإقرارات الضريبية والفواتير الإلكترونية وسجلات الخصم الضريبي",
                p =>
                    (
                        p.Resource == "invoices"
                        || p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    )
                    && p.Action == "view"
            ),
            (
                "REFUND_OFFICER",
                "Refunds & Settlement Specialist",
                "أخصائي التسويات والاستردادات المالية",
                "Processes authorized booking cancellations, deposit releases, and credit adjustments",
                "تنفيذ استرداد مبالغ الحجوزات الملغاة وإرجاع التأمينات وإشعارات الدائن",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "invoices"
                    || p.Resource == "transactions"
            ),
            (
                "ACCTS_PAYABLE",
                "Accounts Payable & Vendor Accountant",
                "محاسب الموردين والمدفوعات التشغيلية",
                "Reconciles supplier invoices for turf seeds, pool chemicals, and sports equipment",
                "تسوية مستحقات موردي البذور ومواد تعقيم المسابح ومستلزمات الملاعب",
                p =>
                    p.Resource.StartsWith("finance.", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "party-organizations" && p.Action == "view")
            ),
            (
                "POS_CASHIER",
                "Facility Cashier & Point-of-Sale Clerk",
                "أمين الصندوق ونقاط البيع الميدانية",
                "Collects on-premise court payments, locker rentals, and match day tickets",
                "تحصيل رسوم الملاعب وتأجير الخزائن وتذاكر الدخول الميدانية عبر الكاشير",
                p =>
                    p.Resource == "transactions"
                    || (
                        p.Resource == "reservations"
                        && (p.Action == "view" || p.Action == "checkin")
                    )
            ),
            // Facility Engineering & Maintenance
            (
                "FACILITY_ENG",
                "Head of Facility Engineering",
                "مدير الإدارة الهندسية والمرافق",
                "Maintains sports facilities, HVAC, stadium floodlights, and pumps",
                "صيانة المنشآت الهندسية وأنظمة الإضاءة والمضخات ومكافحة الحريق",
                p =>
                    p.Resource.StartsWith("venue.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "TURF_ENGINEER",
                "Agronomist & Turf Specialist",
                "مهندس المسطحات الخضراء والري",
                "Oversees natural turf aeration, irrigation schedules, and hybrid grass density",
                "متابعة تهوية وتسميد وقص العشب الطبيعي وأنظمة الري الآلي",
                p =>
                    p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "SAFETY_OFFICER",
                "Health, Safety & Security Steward",
                "مسؤول السلامة والصحة والأمن الرياضي",
                "Ensures spectator safety, emergency exits, and crowd management standards",
                "ضمان معايير السلامة العامة ومخارج الطوارئ والتأمين الرياضي",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("safety", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "HVAC_TECH",
                "Aquatic & Mechanical Technician",
                "فني الأنظمة الكهروميكانيكية والمسابح",
                "Maintains pool chlorination, water filtration, and conditioning equipment",
                "صيانة أنظمة فلترة المسابح ومعالجة المياه والتكييف المركزي",
                p =>
                    p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "HEAD_LIFEGUARD",
                "Aquatic Safety & Chief Lifeguard",
                "رئيس المنقذين والسلامة المائية",
                "Monitors pool safety protocols, chemical balance, and swimmer supervision",
                "الإشراف على سلامة السباحين والمضخات ونقاط الإنقاذ السريع",
                p =>
                    (p.Resource == "facilities" || p.Resource == "reservations")
                    && p.Action == "view"
            ),
            (
                "LOCKER_STEWARD",
                "Locker Rooms & Facility Steward",
                "مشرف غرف تبديل الملابس والخزائن",
                "Supervises locker room hygiene, key allocation, and player amenities",
                "الإشراف على نظافة غرف الملابس وتخصيص الخزائن ومستلزمات اللاعبين",
                p =>
                    (p.Resource == "facilities" && p.Action == "view")
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            // Security & Site Operations
            (
                "SECURITY_CHIEF",
                "Campus Security & Surveillance Chief",
                "مدير الأمن والحراسة والمراقبة بالكاميرات",
                "Oversees perimeter guards, CCTV monitoring, and emergency procedures",
                "الإشراف على بوابات المجمع ومنظومة كاميرات المراقبة وخطط الطوارئ",
                p =>
                    p.Resource.Contains("security", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "ACCESS_CONTROL",
                "Smart Badge & Turnstiles Specialist",
                "أخصائي البوابات الإلكترونية والبطاقات الذكية",
                "Manages automated turnstiles, RFID membership wristbands, and gate privileges",
                "برمجة بوابات الدخول الإلكترونية وأساور العضويات المشفرة وصلاحيات الدخول",
                p =>
                    p.Resource.Contains("parties", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "PARKING_MGR",
                "VIP & Facility Parking Operations Lead",
                "مشرف المواقف وخدمات ركن السيارات",
                "Directs spectator traffic flow, VIP reserved bays, and team bus access",
                "تنظيم حركة المركبات وحجوزات مواقف كبار الزوار وحافلات الفرق الرياضية",
                p =>
                    (p.Resource == "facilities" || p.Resource == "reservations")
                    && p.Action == "view"
            ),
            // Compliance, Legal & Audit
            (
                "DPO",
                "Data Protection & Privacy Officer",
                "مسؤول حماية البيانات والخصوصية",
                "Audits consent records, retention schedules, and subject access requests",
                "متابعة سجلات الموافقة وسياسات الاستبقاء وسجلات الخصوصية",
                p =>
                    p.Resource.StartsWith("compliance_", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "parties" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "LEGAL_COUNSEL",
                "Sports Legal & Contract Officer",
                "المستشار القانوني والعقود الرياضية",
                "Reviews athlete agreements, sponsorship deals, and academy liability waivers",
                "مراجعة عقود اللاعبين واتفاقيات الرعاية وإقرارات المسؤولية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("contract", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("regulation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "REGULATION_AUDITOR",
                "League Compliance & Regulatory Auditor",
                "مدقق اللوائح والاشتراطات الرسمية",
                "Audits facility licensing, sports federation compliance, and match certifications",
                "تدقيق تراخيص المنشآت والامتثال لمتطلبات الاتحادات الرياضية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("policy", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "OPERATIONS_AUDITOR",
                "Internal Operations & Quality Auditor",
                "مدقق الجودة والعمليات الداخلية",
                "Conducts operational compliance audits across facility hygiene and customer service",
                "مراجعة جودة العمليات التشغيلية ومعايير النظافة والخدمة المقدمة للأعضاء",
                p =>
                    p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "facilities" || p.Resource == "reservations")
                        && p.Action == "view"
                    )
            ),
            // Analytics, Marketing & Media
            (
                "SPORTS_ANALYST",
                "Performance & Video Analyst",
                "محلل الأداء الفني والبيانات الرياضية",
                "Analyzes match statistics, facility utilization heatmaps, and athlete KPIs",
                "تحليل إحصائيات المباريات ومعدلات إشغال الملاعب ومؤشرات الأداء",
                p =>
                    p.Resource.Contains("analytics", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("dashboard", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "MARKETING_LEAD",
                "Community Outreach & Marketing Lead",
                "مسؤول التسويق والمبادرات المجتمعية",
                "Coordinates tournament branding, public open days, and community sports programs",
                "تنظيم حملات تسويق البطولات والأيام الرياضية المفتوحة والفعاليات",
                p =>
                    p.Resource.Contains("communication", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("campaign", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("marketplace", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "BROADCAST_LEAD",
                "Match Streaming & Video Production Lead",
                "مسؤول البث المباشر والإنتاج الإعلامي",
                "Operates live pitch cameras, scoreboard streaming, and tactical recording",
                "تشغيل كاميرات البث بالملاعب والشاشات الإلكترونية والتسجيل التكتيكي",
                p =>
                    p.Resource.Contains("media", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "DIGITAL_COMM",
                "Digital Communications & Push Alerts Lead",
                "أخصائي الإعلام الرقمي والإشعارات الفورية",
                "Publishes mobile app broadcasts, SMS alerts, and tournament schedule changes",
                "إرسال الإشعارات الفورية للأعضاء ورسائل الجوال بالتحديثات والتعديلات",
                p =>
                    p.Resource.Contains("communication", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "SPONSOR_EXEC",
                "Commercial Partnerships & Sponsorship Executive",
                "مسؤول الرعايات والشراكات التجارية",
                "Manages pitch-side advertising boards, sponsor activations, and club corporate relations",
                "إدارة لوحات الإعلانات بالملاعب وعقود الرعاية والشركاء التجاريين",
                p =>
                    (
                        p.Resource == "party-organizations"
                        || p.Resource == "parties"
                        || p.Resource == "facilities"
                    )
                    && p.Action == "view"
            ),
            (
                "EVENT_COORD",
                "Matchday Hospitality & Events Planner",
                "منسق الفعاليات والمناسبات الخاصة",
                "Plans private pitch bookings, corporate sports days, and trophy celebrations",
                "تنسيق الفعاليات الرياضية للشركات وحفلات التتويج والمناسبات الخاصة بالمجمع",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            // Store, Procurement & Retail
            (
                "STORE_MGR",
                "Pro Shop & Sports Retail Manager",
                "مدير متجر الأدوات والملابس الرياضية",
                "Manages club merchandise, racket stringing services, and sports equipment sales",
                "إدارة متجر النادي ومبيعات الملابس وخدمات صيانة وشد مضارب التنس والبادل",
                p =>
                    (
                        p.Resource == "party-people"
                        || p.Resource == "parties"
                        || p.Resource.StartsWith(
                            "catalog-pricing.",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    && p.Action == "view"
            ),
            (
                "PROCUREMENT_MGR",
                "Equipment Procurement & Supply Chain Lead",
                "مدير المشتريات والتجهيزات الرياضية",
                "Sources sports equipment, turf fertilizer, swimming chemicals, and uniforms",
                "التعاقد مع موردي المستلزمات الرياضية والأسمدة ومعدات النادي",
                p =>
                    (p.Resource == "party-organizations" && p.Action == "view")
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            // IT & Infrastructure
            (
                "IT_SUPPORT",
                "On-Premises IT & Network Technician",
                "أخصائي نظم المعلومات والشبكات بالمقر",
                "Maintains turnstile Wi-Fi, POS cash registers, scoreboard connectivity, and servers",
                "صيانة شبكات الملاعب والاتصال بنقاط البيع والشاشات وأجهزة البوابات",
                p =>
                    p.Resource.Contains("system", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "CUSTOM_FIELDS_ADM",
                "Attributes & Taxonomy Architect",
                "مدير الحقول المخصصة وتصنيفات البيانات",
                "Customizes member registration forms, court attributes, and player medical metadata",
                "تخصيص نماذج تسجيل الأعضاء وخصائص الملاعب والبيانات الطبية",
                p =>
                    p.Resource.Contains("custom", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "INTEGRATIONS_SPEC",
                "API & Webhook Integrations Specialist",
                "أخصائي التكامل البرمجي والربط السحابي",
                "Configures third-party payment gateways, federation API feeds, and booking webhooks",
                "إعداد بوابات الدفع الإلكتروني والربط مع أنظمة الاتحادات الرياضية",
                p =>
                    p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("webhook", StringComparison.OrdinalIgnoreCase)
            ),
            // Commercial & CRM Operations
            (
                "CRM_MANAGER",
                "Commercial CRM Manager",
                "مدير علاقات العملاء والمبيعات",
                "Manages end-to-end commercial pipeline, leads, opportunities, deals, stage overrides, and pipeline structures",
                "إدارة خطوط المبيعات والفرص البيعية وتجاوز المراحل وإعدادات نظام العملاء",
                p =>
                    p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "workspaces.crm.access"
            ),
            (
                "CRM_SALES_REP",
                "Commercial Sales Representative",
                "مندوب المبيعات والفرص التجارية",
                "Manages leads, commercial accounts, contacts, and opportunities with stage progression without stage override or pipeline management privileges",
                "متابعة العملاء والفرص البيعية وتحديث المراحل دون صلاحية التجاوز أو تعديل خطوط البيع",
                p =>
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
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
        };

        var tenantNames = tenantCode switch
        {
            "AHLY" => new (string First, string Last)[]
            {
                ("Tamer", "Hosny"),
                ("Sherif", "Ikrami"),
                ("Mariam", "Nour"),
                ("Hossam", "El-Badry"),
                ("Nader", "Shawky"),
                ("Tarek", "Yehia"),
                ("Essam", "El-Hadary"),
                ("Hazem", "Emam"),
                ("Walid", "Soliman"),
                ("Ahmed", "Fathy"),
                ("Mohamed", "Barakat"),
                ("Sayed", "Moawad"),
                ("Wael", "Gomaa"),
                ("Emad", "Moteab"),
                ("Amr", "El-Sulaya"),
                ("Ali", "Maaloul"),
                ("Percy", "Tau"),
                ("Hussein", "El-Shahat"),
                ("Afsha", "Magdy"),
                ("Akram", "Tawfik"),
                ("Yasser", "Ibrahim"),
                ("Rami", "Rabia"),
                ("Aliou", "Dieng"),
                ("Kahraba", "Mahmoud"),
                ("Taher", "Mohamed"),
                ("Marwan", "Attia"),
                ("Khaled", "Bibo"),
                ("Sayed", "Abdel-Hafiz"),
                ("Mohamed", "El-Shenawy"),
                ("Hamdy", "Fathy"),
                ("Ayman", "Ashraf"),
                ("Mahmoud", "Metwally"),
                ("Ahmed", "Abdel-Kader"),
                ("Shady", "Hussein"),
                ("Bruno", "Savio"),
                ("Mostafa", "Shobeir"),
                ("Karim", "Fouad"),
                ("Mohamed", "Hany"),
                ("Amr", "Gamal"),
                ("Ahmed", "El-Sheikh"),
                ("Moamen", "Zakaria"),
                ("Abdallah", "El-Said"),
                ("Hossam", "Ghaly"),
                ("Mohamed", "Shawky"),
                ("Wael", "Riad"),
                ("Ahmed", "Belal"),
                ("Osama", "Hosny"),
                ("Gilberto", "Sebastiao"),
                ("Flavio", "Amado"),
                ("Manuel", "Jose"),
                ("Sayed", "Abdel-Naeem"),
                ("Ibrahim", "Saeed"),
                ("Hany", "Ramzy"),
                ("Yasser", "Rayan"),
                ("Hady", "Khashaba"),
                ("Hesham", "Hanafy"),
                ("Reda", "Shehata"),
                ("Ahmed", "Nagy"),
                ("Fikry", "Saleh"),
                ("Tarek", "Soliman"),
            },
            "CITY" => new (string First, string Last)[]
            {
                ("Jack", "Grealish"),
                ("Kevin", "DeBruyne"),
                ("Phil", "Foden"),
                ("Pep", "Guardiola"),
                ("Erling", "Haaland"),
                ("Rodri", "Cascante"),
                ("Bernardo", "Silva"),
                ("Ruben", "Dias"),
                ("John", "Stones"),
                ("Kyle", "Walker"),
                ("Ederson", "Moraes"),
                ("Manuel", "Akanji"),
                ("Nathan", "Ake"),
                ("Josko", "Gvardiol"),
                ("Mateo", "Kovacic"),
                ("Jeremy", "Doku"),
                ("Julian", "Alvarez"),
                ("Rico", "Lewis"),
                ("Stefan", "Ortega"),
                ("Scott", "Carson"),
                ("Oscar", "Bobb"),
                ("Brian", "Kidd"),
                ("Txiki", "Begiristain"),
                ("Ferran", "Soriano"),
                ("Simon", "Wilson"),
                ("Lee", "Nobes"),
                ("Richard", "Pemberton"),
                ("Sam", "Erith"),
                ("David", "Silva"),
                ("Sergio", "Aguero"),
                ("Vincent", "Kompany"),
                ("Yaya", "Toure"),
                ("Pablo", "Zabaleta"),
                ("Fernandinho", "Roza"),
                ("Joe", "Hart"),
                ("Gael", "Clichy"),
                ("Aleksandar", "Kolarov"),
                ("James", "Milner"),
                ("Gareth", "Barry"),
                ("Joleon", "Lescott"),
                ("Micah", "Richards"),
                ("Nigel", "deJong"),
                ("Carlos", "Tevez"),
                ("Edin", "Dzeko"),
                ("Mario", "Balotelli"),
                ("Samir", "Nasri"),
                ("Jesus", "Navas"),
                ("Alvaro", "Negredo"),
                ("Martin", "Demichelis"),
                ("Bacary", "Sagna"),
                ("Wilfried", "Bony"),
                ("Fabian", "Delph"),
                ("Nicolas", "Otamendi"),
                ("Raheem", "Sterling"),
                ("Leroy", "Sane"),
                ("Gabriel", "Jesus"),
                ("Ilkay", "Gundogan"),
                ("Claudio", "Bravo"),
                ("Aymeric", "Laporte"),
                ("Riyad", "Mahrez"),
            },
            "FALCON" => new (string First, string Last)[]
            {
                ("Tariq", "Mansour"),
                ("Saeed", "Al-Ghaithi"),
                ("Fatima", "Al-Zahra"),
                ("Omar", "Al-Futtaim"),
                ("Khalid", "Al-Qasimi"),
                ("Mansour", "Al-Nahyan"),
                ("Rashid", "Al-Maktoum"),
                ("Hamdan", "Al-Falasi"),
                ("Zayed", "Al-Nuaimi"),
                ("Sultan", "Al-Bawardi"),
                ("Reem", "Al-Hashemi"),
                ("Maryam", "Al-Suwaidi"),
                ("Shaikha", "Al-Marri"),
                ("Latifa", "Al-Otaiba"),
                ("Salem", "Al-Dhaheri"),
                ("Nasser", "Al-Shamsi"),
                ("Mubarak", "Al-Romaithi"),
                ("Butti", "Al-Ghurair"),
                ("Ahmed", "Bin-Huraiz"),
                ("Suhail", "Al-Mazrouei"),
                ("Humaid", "Al-Qatami"),
                ("Obaid", "Al-Tayer"),
                ("Ghanim", "Al-Hajeri"),
                ("Khalfan", "Al-Rumaithi"),
                ("Mattar", "Al-Tayer"),
                ("Helal", "Al-Marri"),
                ("Hesham", "Al-Qassim"),
                ("Essa", "Al-Ghurair"),
                ("Bader", "Al-Olama"),
                ("Fahad", "Al-Gergawi"),
                ("Marwan", "Bin-Ghalita"),
                ("Saeed", "Hareb"),
                ("Nasser", "Al-Rahma"),
                ("Amna", "Al-Haddad"),
                ("Zahra", "Lari"),
                ("Nada", "Al-Bedwawi"),
                ("Yousuf", "Al-Matrooshi"),
                ("Ali", "Khasif"),
                ("Ismail", "Matar"),
                ("Omar", "Abdulrahman"),
                ("Ahmed", "Khalil"),
                ("Ali", "Mabkhout"),
                ("Majed", "Nasser"),
                ("Walid", "Abbas"),
                ("Mohanad", "Salem"),
                ("Habib", "Fardan"),
                ("Khamis", "Esmail"),
                ("Ismail", "Al-Hammadi"),
                ("Bandar", "Al-Ahbabi"),
                ("Khalfan", "Mubarak"),
                ("Ali", "Salmin"),
                ("Tahnoun", "Al-Zaabi"),
                ("Yahya", "Al-Ghassani"),
                ("Harib", "Abdalla"),
                ("Khalid", "Eisa"),
                ("Mohammed", "Al-Attas"),
                ("Shahin", "Abdulrahman"),
                ("Abdullah", "Idris"),
                ("Majed", "Hassan"),
                ("Yousef", "Jaber"),
            },
            "APEX" => new (string First, string Last)[]
            {
                ("Liam", "Miller"),
                ("Chloe", "Davis"),
                ("Marcus", "Vance"),
                ("Sarah", "Jenkins"),
                ("Tyler", "Durden"),
                ("Jackson", "Reed"),
                ("Brandon", "Cole"),
                ("Logan", "Wright"),
                ("Mason", "Taylor"),
                ("Ethan", "Hunt"),
                ("Lucas", "Scott"),
                ("Harper", "Lee"),
                ("Evelyn", "Carter"),
                ("Abigail", "Adams"),
                ("Emily", "Stone"),
                ("Madison", "Clark"),
                ("Noah", "Bennett"),
                ("Oliver", "Queen"),
                ("Aiden", "Shaw"),
                ("Caleb", "Rivers"),
                ("Dylan", "McKay"),
                ("Luke", "Skywalker"),
                ("Nathan", "Drake"),
                ("Connor", "Kenway"),
                ("Austin", "Powers"),
                ("Travis", "Bickle"),
                ("Wyatt", "Earp"),
                ("Hunter", "Thompson"),
                ("Bradley", "Cooper"),
                ("Christian", "Bale"),
                ("Matthew", "McConaughey"),
                ("Woody", "Harrelson"),
                ("Denzel", "Washington"),
                ("Morgan", "Freeman"),
                ("Samuel", "Jackson"),
                ("Harrison", "Ford"),
                ("Tom", "Hanks"),
                ("Robert", "Downey"),
                ("Chris", "Evans"),
                ("Chris", "Hemsworth"),
                ("Mark", "Ruffalo"),
                ("Jeremy", "Renner"),
                ("Scarlett", "Johansson"),
                ("Elizabeth", "Olsen"),
                ("Brie", "Larson"),
                ("Zoe", "Saldana"),
                ("Paul", "Rudd"),
                ("Benedict", "Cumberbatch"),
                ("Tom", "Holland"),
                ("Chadwick", "Boseman"),
                ("Michael", "Jordan"),
                ("Kobe", "Bryant"),
                ("LeBron", "James"),
                ("Stephen", "Curry"),
                ("Kevin", "Durant"),
                ("Shaquille", "ONeal"),
                ("Tim", "Duncan"),
                ("Dirk", "Nowitzki"),
                ("Steve", "Nash"),
                ("Giannis", "Antetokounmpo"),
            },
            _ => new (string First, string Last)[] // COMMUNITY
            {
                ("Kareem", "Said"),
                ("Nour", "Ibrahim"),
                ("Mostafa", "Gamal"),
                ("Yasmine", "Adel"),
                ("Inas", "Mahmoud"),
                ("Farida", "Samer"),
                ("Hend", "Bassam"),
                ("Radwa", "Ashraf"),
                ("Amira", "Tawfiq"),
                ("Dina", "Fouad"),
                ("Salma", "Hassan"),
                ("Rana", "El-Sayed"),
                ("Sherine", "Reda"),
                ("Aya", "Mansour"),
                ("Heba", "Kamel"),
                ("Nihal", "Anwar"),
                ("Ghada", "Sami"),
                ("Mai", "Ezzat"),
                ("Rasha", "Mahdy"),
                ("Zeinab", "Lotfy"),
                ("Omnia", "Magdy"),
                ("Nada", "Bahaa"),
                ("Donia", "Samir"),
                ("Yousra", "Mohsen"),
                ("Asmaa", "Galal"),
                ("Basma", "Wahba"),
                ("Reham", "Saeed"),
                ("Menna", "Shalaby"),
                ("Hatem", "Fahmy"),
                ("Tarek", "Lotfy"),
                ("Khaled", "El-Sawy"),
                ("Bassem", "Samra"),
                ("Maged", "El-Kedwany"),
                ("Bayoumi", "Fouad"),
                ("Sayed", "Ragab"),
                ("Ahmed", "Dawood"),
                ("Mohamed", "Mamdouh"),
                ("Asser", "Yassin"),
                ("Eyass", "Abdel-Monem"),
                ("Amr", "Youssef"),
                ("Ahmed", "Hatoum"),
                ("Karim", "Mahmoud"),
                ("Sherif", "Mounir"),
                ("Fathy", "Abdel-Wahab"),
                ("Mostafa", "Khater"),
                ("Mohamed", "Anwar"),
                ("Ali", "Rabie"),
                ("Hamdy", "El-Merghany"),
                ("Osama", "Abbas"),
                ("Hassan", "Hosny"),
                ("Lotfy", "Labeeb"),
                ("Salah", "Abdallah"),
                ("Ezzat", "Abu-Ouf"),
                ("Hussein", "Fahmy"),
                ("Mahmoud", "Hemida"),
                ("Farouk", "El-Fishawy"),
                ("Nour", "El-Sherif"),
                ("Mahmoud", "Yassin"),
                ("Ahmed", "Zaki"),
                ("Adel", "Emam"),
            },
        };

        string phonePrefix = tenantCode switch
        {
            "AHLY" => "+20101111",
            "CITY" => "+44791112",
            "FALCON" => "+97150111",
            "APEX" => "+1512555",
            _ => "+20120000",
        };

        for (int i = 0; i < roleTemplates.Length; i++)
        {
            var tpl = roleTemplates[i];
            var (first, last) = tenantNames[i % tenantNames.Length];
            var phone = $"{phonePrefix}{1000 + i:D4}";

            Guid adminId;
            Guid roleId;

            if (tpl.Suffix == "BOOKING" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyBookingCoordinatorAdminId;
                roleId = DevSeedConstants.AhlyBookingCoordinatorRoleId;
            }
            else if (tpl.Suffix == "BOOKING" && tenantCode == "CITY")
            {
                adminId = DevSeedConstants.CityBookingCoordinatorAdminId;
                roleId = DevSeedConstants.CityBookingCoordinatorRoleId;
            }
            else if (tpl.Suffix == "BOOKING" && tenantCode == "FALCON")
            {
                adminId = DevSeedConstants.FalconBookingCoordinatorAdminId;
                roleId = DevSeedConstants.FalconBookingCoordinatorRoleId;
            }
            else if (tpl.Suffix == "BOOKING" && tenantCode == "APEX")
            {
                adminId = DevSeedConstants.ApexBookingCoordinatorAdminId;
                roleId = DevSeedConstants.ApexBookingCoordinatorRoleId;
            }
            else if (tpl.Suffix == "FINANCE" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyFinanceOfficerAdminId;
                roleId = DevSeedConstants.AhlyFinanceOfficerRoleId;
            }
            else if (tpl.Suffix == "FINANCE" && tenantCode == "CITY")
            {
                adminId = DevSeedConstants.CityFinanceOfficerAdminId;
                roleId = DevSeedConstants.CityFinanceOfficerRoleId;
            }
            else if (tpl.Suffix == "FINANCE" && tenantCode == "FALCON")
            {
                adminId = DevSeedConstants.FalconFinanceOfficerAdminId;
                roleId = DevSeedConstants.FalconFinanceOfficerRoleId;
            }
            else if (tpl.Suffix == "FINANCE" && tenantCode == "APEX")
            {
                adminId = DevSeedConstants.ApexFinanceOfficerAdminId;
                roleId = DevSeedConstants.ApexFinanceOfficerRoleId;
            }
            else if (tpl.Suffix == "FRONT_DESK" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyFrontDeskAdminId;
                roleId = DevSeedConstants.AhlyFrontDeskRoleId;
            }
            else if (tpl.Suffix == "FRONT_DESK" && tenantCode == "FALCON")
            {
                adminId = DevSeedConstants.FalconFrontDeskAdminId;
                roleId = DevSeedConstants.FalconFrontDeskRoleId;
            }
            else if (tpl.Suffix == "HEAD_COACH" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyHeadCoachAdminId;
                roleId = DevSeedConstants.AhlyHeadCoachRoleId;
            }
            else if (tpl.Suffix == "HEAD_COACH" && tenantCode == "CITY")
            {
                adminId = DevSeedConstants.CityHeadCoachAdminId;
                roleId = DevSeedConstants.CityHeadCoachRoleId;
            }
            else if (tpl.Suffix == "DPO" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyComplianceOfficerAdminId;
                roleId = DevSeedConstants.AhlyComplianceOfficerRoleId;
            }
            else if (tpl.Suffix == "DPO" && tenantCode == "FALCON")
            {
                adminId = DevSeedConstants.FalconComplianceOfficerAdminId;
                roleId = DevSeedConstants.FalconComplianceOfficerRoleId;
            }
            else if (tpl.Suffix == "CRM_MANAGER" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyCrmManagerAdminId;
                roleId = DevSeedConstants.AhlyCrmManagerRoleId;
            }
            else if (tpl.Suffix == "CRM_SALES_REP" && tenantCode == "AHLY")
            {
                adminId = DevSeedConstants.AhlyCrmSalesRepAdminId;
                roleId = DevSeedConstants.AhlyCrmSalesRepRoleId;
            }
            else
            {
                adminId = DevSeedConstants.CreateDeterministicGuid(tenantId, "admin", i + 10);
                roleId = DevSeedConstants.CreateDeterministicGuid(tenantId, "role", i + 10);
            }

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
                        || (p.Resource == "parties" && p.Action == "view")
                )
            );
        }

        // Seed each persona role, role-permissions, admin, and admin-role
        foreach (var persona in personas)
        {
            var roleCode = $"T_{tenantCode}_{persona.RoleSuffix}";
            var role = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    r => r.Id == persona.RoleId || (r.Code == roleCode && r.TenantId == tenantId),
                    ct
                );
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Roles.AddAsync(role, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                role.Code = roleCode;
                role.NameEn = $"{persona.RoleNameEn} - {tenantCode}";
                role.NameAr = $"{persona.RoleNameAr} - {tenantCode}";
                role.DescriptionEn = persona.RoleDescEn;
                role.DescriptionAr = persona.RoleDescAr;
                role.IsActive = true;
                await context.SaveChangesAsync(ct);
            }

            var eligible = tenantEligiblePerms
                .Where(persona.PermissionSelector)
                .GroupBy(x => x.Id)
                .Select(g => g.First())
                .ToList();
            var existingRolePermIds = await context
                .RolePermissions.IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(ct);
            var existingPermSet = existingRolePermIds.ToHashSet();
            var isSalesRep = persona.RoleSuffix == "CRM_SALES_REP";

            var missingPerms = eligible
                .Where(x => !existingPermSet.Contains(x.Id))
                .Select(x => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = x.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson =
                        isSalesRep
                        && x.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                            : "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                })
                .ToList();

            if (missingPerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            if (isSalesRep)
            {
                var existingSalesPerms = await context
                    .RolePermissions.IgnoreQueryFilters()
                    .Where(rp => rp.RoleId == role.Id)
                    .ToListAsync(ct);
                var modified = false;
                foreach (var rp in existingSalesPerms)
                {
                    var perm = eligible.FirstOrDefault(p => p.Id == rp.PermissionId);
                    if (
                        perm != null
                        && perm.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        if (
                            rp.RestrictedFieldsJson
                            != "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                        )
                        {
                            rp.RestrictedFieldsJson =
                                "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]";
                            modified = true;
                        }
                    }
                }
                if (modified)
                {
                    await context.SaveChangesAsync(ct);
                }
            }

            var existingAdmin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == persona.AdminId
                        || a.Username == persona.Username
                        || (a.TenantId == tenantId && a.Email == persona.Email),
                    ct
                );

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
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Admins.AddAsync(admin, ct);
                await context.SaveChangesAsync(ct);
                adminId = admin.Id;
                logger.LogInformation(
                    "Seeded Departmental Persona: {Email} ({RoleName}) with password 'P@ssw0rd'",
                    persona.Email,
                    persona.RoleNameEn
                );
            }
            else
            {
                existingAdmin.PasswordHash = hashedPassword;
                existingAdmin.IsActive = true;
                existingAdmin.IsAccountActivated = true;
                existingAdmin.IsProtected = false;
                existingAdmin.FailedLoginAttempts = 0;
                await context.SaveChangesAsync(ct);
                adminId = existingAdmin.Id;
            }

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == role.Id, ct)
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        RoleId = role.Id,
                        TenantId = tenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }

        // 7. Suspended Staff Account (Security lockout & deactivation testing)
        var suspendedInfo = tenantCode switch
        {
            "AHLY" => (
                DevSeedConstants.AhlySuspendedAdminId,
                "Mostafa",
                "Fathy",
                "+201088887771",
                DevSeedConstants.AhlyBookingCoordinatorRoleId
            ),
            "CITY" => (
                DevSeedConstants.CitySuspendedAdminId,
                "Phil",
                "Jones",
                "+447911122233",
                DevSeedConstants.CityBookingCoordinatorRoleId
            ),
            "FALCON" => (
                DevSeedConstants.FalconSuspendedAdminId,
                "Khalid",
                "Al-Qasimi",
                "+971501112233",
                DevSeedConstants.FalconBookingCoordinatorRoleId
            ),
            _ => default,
        };

        if (suspendedInfo != default)
        {
            var suspUsername = $"{tenantCode.ToLower()}suspended";
            var suspEmail = $"{tenantCode.ToLower()}.suspended@scripe-dev.local";

            var existingSusp = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == suspendedInfo.Item1
                        || a.Username == suspUsername
                        || (a.TenantId == tenantId && a.Email == suspEmail),
                    ct
                );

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
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                };
                await context.Admins.AddAsync(suspAdmin, ct);
                await context.SaveChangesAsync(ct);
                suspAdminId = suspAdmin.Id;
                logger.LogInformation(
                    "Seeded Suspended Staff Account: {Email} (Deactivated, Locked Out)",
                    suspEmail
                );
            }
            else
            {
                existingSusp.PasswordHash = hashedPassword;
                existingSusp.IsActive = false;
                existingSusp.IsAccountActivated = false;
                existingSusp.IsProtected = false;
                existingSusp.FailedLoginAttempts = 5;
                existingSusp.LockoutEnd = DateTime.UtcNow.AddYears(1);
                existingSusp.DeactivationReason = "Administrative Security Hold";
                await context.SaveChangesAsync(ct);
                suspAdminId = existingSusp.Id;
            }

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.AdminId == suspAdminId && ar.RoleId == suspendedInfo.Item5,
                        ct
                    )
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = suspAdminId,
                        RoleId = suspendedInfo.Item5,
                        TenantId = tenantId,
                        InheritToChildren = false,
                        IsActive = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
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
        var existingUsernames = (
            await context.Users.IgnoreQueryFilters().Select(u => u.Username).ToListAsync(ct)
        ).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingUserIds = (
            await context.Users.IgnoreQueryFilters().Select(u => u.Id).ToListAsync(ct)
        ).ToHashSet();

        // 1. Well-known shared cross-tenant users
        var wellKnownUsers = new[]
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
                TenantId = DevSeedConstants.AhlyTenantId,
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
                TenantId = DevSeedConstants.AhlyTenantId,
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
                TenantId = DevSeedConstants.FalconTenantId,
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
                TenantId = DevSeedConstants.AhlyTenantId,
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
                TenantId = DevSeedConstants.FalconTenantId,
            },
        };

        foreach (var u in wellKnownUsers)
        {
            if (!existingUserIds.Contains(u.Id) && !existingUsernames.Contains(u.Username))
            {
                await context.Users.AddAsync(
                    new User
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
                        CreatedAt = DateTime.UtcNow.AddMonths(-10),
                    },
                    ct
                );
                existingUserIds.Add(u.Id);
                existingUsernames.Add(u.Username);
            }
        }
        await context.SaveChangesAsync(ct);

        // 2. Seed 300 portal user accounts per tenant aligned 1:1 with PartyKernel contacts
        var tenantData = new[]
        {
            (DevSeedConstants.AhlyTenantId, "AHLY", "+2010", "ahly-sports.example"),
            (DevSeedConstants.CityTenantId, "CITY", "+4479", "cityfootball.example"),
            (DevSeedConstants.FalconTenantId, "FALCON", "+97150", "falconsports.example"),
            (DevSeedConstants.ApexTenantId, "APEX", "+1512", "apexchampions.example"),
            (DevSeedConstants.CommunityTenantId, "COMMUNITY", "+2012", "alexsports.example"),
        };

        var newUsers = new List<User>();
        foreach (var (tenantId, code, phonePrefix, emailDomain) in tenantData)
        {
            for (int i = 1; i <= 300; i++)
            {
                var userId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", i);
                if (existingUserIds.Contains(userId))
                    continue;

                var username = $"{code.ToLower()}_user_{i:D3}";
                if (existingUsernames.Contains(username))
                    continue;

                string email = $"{code.ToLower()}.user{i:D3}@{emailDomain}";
                string phone = $"{phonePrefix}{i:D4}{i * 7 % 10000:D4}";

                bool isMinor = i <= 80;
                DateTime dob = isMinor
                    ? DateTime.UtcNow.AddYears(-8 - (i % 9)).Date
                    : DateTime.UtcNow.AddYears(-20 - (i % 35)).Date;

                newUsers.Add(
                    new User
                    {
                        Id = userId,
                        Username = username,
                        Email = email,
                        FirstName = $"Athlete{i}",
                        LastName = $"{code}Member",
                        BirthDate = dob,
                        PhoneNumber = phone,
                        PasswordHash = hashedPassword,
                        TenantId = tenantId,
                        IsEmailVerified = true,
                        IsPhoneVerified = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                existingUserIds.Add(userId);
                existingUsernames.Add(username);
            }
        }

        if (newUsers.Count > 0)
        {
            await context.Users.AddRangeAsync(newUsers, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded {Count} expanded multi-tenant portal users aligned with PartyKernel ✅",
                newUsers.Count
            );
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
                ModuleTag = "Identity",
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
                ModuleTag = "Identity",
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
                ModuleTag = "Venue",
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
                ModuleTag = "PartyKernel",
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
                ModuleTag = "Entitlements",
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
                ModuleTag = "Venue",
            },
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
        };

        foreach (var p in providers)
        {
            if (
                !await context
                    .IdentityProviders.IgnoreQueryFilters()
                    .AnyAsync(x => x.Slug == p.Slug && x.TenantId == p.TenantId, ct)
            )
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
                Description =
                    "Official native mobile client for coaches and pitch-side evaluators.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new OAuthApplication
            {
                Id = Guid.NewGuid(),
                DisplayName = "SCRIPE Athlete & Parent Portal",
                ClientId = "scripe-athlete-portal",
                ClientType = "public",
                RedirectUrisJson =
                    "[\"http://localhost:3000/auth/callback\",\"https://portal.scripe.local/auth/callback\"]",
                PostLogoutRedirectUrisJson = "[\"http://localhost:3000/auth/logout\"]",
                AllowedScopes = "openid profile email offline_access",
                AllowedGrantTypes = "authorization_code refresh_token",
                Protocol = "oidc",
                TenantId = null,
                RequireConsent = false,
                RequirePkce = true,
                Description =
                    "Web portal for registered athletes to inspect schedules and manage enrollments.",
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
        };

        foreach (var app in apps)
        {
            if (
                !await context
                    .OAuthApplications.IgnoreQueryFilters()
                    .AnyAsync(x => x.ClientId == app.ClientId && x.TenantId == app.TenantId, ct)
            )
            {
                await context.OAuthApplications.AddAsync(app, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation(
                    "Seeded OAuthApplication: {DisplayName} ({ClientId})",
                    app.DisplayName,
                    app.ClientId
                );
            }
        }
    }

    private static async Task SeedSovereignAccountWorldDataAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var targetAdmins = new (Guid AdminId, Guid? TenantId, string StaffCode)[]
        {
            (DevSeedConstants.PlatformSuperAdminId, null, "#SCR-SOV-001"),
            (DevSeedConstants.AhlySuperAdminId, DevSeedConstants.AhlyTenantId, "#SCR-AHLY-01"),
            (DevSeedConstants.CitySuperAdminId, DevSeedConstants.CityTenantId, "#SCR-CITY-01"),
        };

        foreach (var target in targetAdmins)
        {
            var admin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == target.AdminId, ct);

            if (admin is null)
                continue;

            if (string.IsNullOrWhiteSpace(admin.StaffCode))
            {
                admin.StaffCode = target.StaffCode;
                admin.Bio = "Enterprise B2B Operations & Multi-Branch Governance Administrator.";
                admin.ClubAffiliation =
                    target.TenantId == null ? "SCRIPE Platform Root" : "Al-Ahly Sporting Club";
                admin.ActiveBranchName =
                    target.TenantId == null ? "Global Control Plane" : "Gezira Headquarters";
                admin.IsAvailableForOperations = true;
            }

            if (
                !await context
                    .AdminSecurityProfiles.IgnoreQueryFilters()
                    .AnyAsync(s => s.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminSecurityProfiles.AddAsync(
                    new AdminSecurityProfile
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        AllowedCidrsJson = "[\"0.0.0.0/0\"]",
                        SupportVerificationPin = "842-910",
                        SupportPinExpiresAtUtc = DateTime.UtcNow.AddHours(12),
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminPreferences.IgnoreQueryFilters()
                    .AnyAsync(p => p.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminPreferences.AddAsync(
                    new AdminPreference
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        SchemaVersion = 4,
                        ThemeMode = "dark",
                        AccentHue = "lime",
                        InterfaceDensity = "comfortable",
                        PrivacyBlurEnabled = false,
                        ReducedMotionEnabled = false,
                        AriaVerbosity = "standard",
                        TypographyScale = 100,
                        LanguageCode = "en",
                        OperatingTimezone = "Africa/Cairo",
                        NumeralSystem = "latn",
                        CalendarSystem = "gregory",
                        FirstDayOfWeek = "saturday",
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminDelegations.IgnoreQueryFilters()
                    .AnyAsync(d => d.PrincipalAdminId == target.AdminId, ct)
            )
            {
                await context.AdminDelegations.AddAsync(
                    new AdminDelegation
                    {
                        Id = Guid.NewGuid(),
                        PrincipalAdminId = target.AdminId,
                        DelegateAdminId = target.AdminId,
                        DelegateDisplayName = "Designated Operations Deputy",
                        TenantId = target.TenantId,
                        DelegationType = "VacationActingAs",
                        GrantedScopesJson = "[\"venue.bookings.read\",\"crm.leads.read\"]",
                        StartsAtUtc = DateTime.UtcNow.AddDays(-1),
                        ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
                        Justification = "Executive Summit Out-of-Office Delegation",
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminPasskeys.IgnoreQueryFilters()
                    .AnyAsync(p => p.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminPasskeys.AddRangeAsync(
                    new[]
                    {
                        new AdminPasskey
                        {
                            Id = Guid.NewGuid(),
                            AdminId = target.AdminId,
                            CredentialId = $"cred_apple_{target.AdminId.ToString("N")[..12]}",
                            PublicKey =
                                "pQECAyYgASFYIJV8SovereignPasskeyAppleTouchIdPublicKeyMaterial2026==",
                            SignatureCounter = 142,
                            Aaguid = "adce0002-35ac-4a43-a094-012444265000",
                            DeviceName = "Executive MacBook Pro M4 (Touch ID)",
                            AttestationType = "direct",
                            Transports = "internal,hybrid",
                            LastUsedAt = DateTime.UtcNow.AddMinutes(-25),
                            IsDiscoverable = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-3),
                        },
                        new AdminPasskey
                        {
                            Id = Guid.NewGuid(),
                            AdminId = target.AdminId,
                            CredentialId = $"cred_yubi_{target.AdminId.ToString("N")[..12]}",
                            PublicKey =
                                "pQECAyYgASFYIJV8SovereignPasskeyYubiKey5NfcPublicKeyMaterial2026==",
                            SignatureCounter = 64,
                            Aaguid = "2fc0579f-8113-47ea-b116-bb5a8db9202a",
                            DeviceName = "YubiKey 5C NFC FIPS (Hardware Security Key)",
                            AttestationType = "enterprise",
                            Transports = "usb,nfc",
                            LastUsedAt = DateTime.UtcNow.AddDays(-2),
                            IsDiscoverable = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-5),
                        },
                    },
                    ct
                );
            }

            if (
                !await context
                    .PersonalAccessTokens.IgnoreQueryFilters()
                    .AnyAsync(t => t.AdminId == target.AdminId, ct)
            )
            {
                var prefix = $"scr_pat_{target.AdminId.ToString("N")[..6]}...";
                await context.PersonalAccessTokens.AddAsync(
                    new PersonalAccessToken
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        Name = "Enterprise ERP & BI Analytics Sync CLI",
                        TokenPrefix = prefix,
                        TokenHash = $"sha256_pat_hash_{target.AdminId.ToString("N")}",
                        ScopesJson = "[\"identity:read\",\"crm:read\",\"venue:read\"]",
                        ExpiresAtUtc = DateTime.UtcNow.AddMonths(6),
                        LastUsedAtUtc = DateTime.UtcNow.AddHours(-1),
                        LastUsedIp = "197.38.14.88",
                        CreatedAt = DateTime.UtcNow.AddMonths(-1),
                    },
                    ct
                );
            }

            if (
                !await context
                    .NotificationPreferences.IgnoreQueryFilters()
                    .AnyAsync(p => p.UserId == target.AdminId, ct)
            )
            {
                var quietStart = new TimeSpan(23, 0, 0);
                var quietEnd = new TimeSpan(7, 0, 0);
                var categories = new[]
                {
                    NotificationCategory.Security,
                    NotificationCategory.System,
                    NotificationCategory.Activity,
                    NotificationCategory.General,
                };
                foreach (var cat in categories)
                {
                    await context.NotificationPreferences.AddRangeAsync(
                        new[]
                        {
                            new NotificationPreference
                            {
                                Id = Guid.NewGuid(),
                                UserId = target.AdminId,
                                Category = cat,
                                Channel = NotificationChannel.InApp,
                                Enabled = true,
                                QuietHoursStart = quietStart,
                                QuietHoursEnd = quietEnd,
                            },
                            new NotificationPreference
                            {
                                Id = Guid.NewGuid(),
                                UserId = target.AdminId,
                                Category = cat,
                                Channel = NotificationChannel.Email,
                                Enabled =
                                    cat
                                        is NotificationCategory.Security
                                            or NotificationCategory.System,
                                QuietHoursStart = quietStart,
                                QuietHoursEnd = quietEnd,
                            },
                            new NotificationPreference
                            {
                                Id = Guid.NewGuid(),
                                UserId = target.AdminId,
                                Category = cat,
                                Channel = NotificationChannel.SMS,
                                Enabled = cat == NotificationCategory.Security,
                                QuietHoursStart = quietStart,
                                QuietHoursEnd = quietEnd,
                            },
                            new NotificationPreference
                            {
                                Id = Guid.NewGuid(),
                                UserId = target.AdminId,
                                Category = cat,
                                Channel = NotificationChannel.Push,
                                Enabled = cat != NotificationCategory.General,
                                QuietHoursStart = quietStart,
                                QuietHoursEnd = quietEnd,
                            },
                        },
                        ct
                    );
                }
            }

            if (
                !await context
                    .UserNotifications.IgnoreQueryFilters()
                    .AnyAsync(n => n.UserId == target.AdminId, ct)
            )
            {
                await context.UserNotifications.AddRangeAsync(
                    new[]
                    {
                        new UserNotification
                        {
                            Id = Guid.NewGuid(),
                            UserId = target.AdminId,
                            TenantId = target.TenantId,
                            Title = "WebAuthn Hardware Passkey Verified",
                            Body =
                                "Executive MacBook Pro M4 (Touch ID) authenticated your enterprise session.",
                            Type = NotificationType.Success,
                            Category = NotificationCategory.Security,
                            ActionUrl = "/account/security",
                            IsRead = false,
                            CreatedAt = DateTime.UtcNow.AddMinutes(-18),
                        },
                        new UserNotification
                        {
                            Id = Guid.NewGuid(),
                            UserId = target.AdminId,
                            TenantId = target.TenantId,
                            Title = "Enterprise Edition Entitlements Active",
                            Body =
                                "Multi-branch B2B entitlements and quota monitors are synchronized for the current billing cycle.",
                            Type = NotificationType.Info,
                            Category = NotificationCategory.System,
                            ActionUrl = "/account/plan",
                            IsRead = true,
                            ReadAt = DateTime.UtcNow.AddHours(-2),
                            CreatedAt = DateTime.UtcNow.AddHours(-4),
                        },
                    },
                    ct
                );
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded Enterprise Account Console v4.0 entities for dev administrators"
        );
    }
}
