using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Services;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
// Core abstractions
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
// Modules
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence.Seeding;

namespace API.Seeding;

/// <summary>
/// Authoritative provisioner for the dedicated non-production SCRIPE Academy UAT environment.
/// Seeds isolated tenant, branches, sports, coach qualifications, guardians, athletes,
/// catalog offerings, enrollments, training groups, finance billing records, and all 8 PBAC personas.
/// Idempotent: safe to run multiple times without duplicating data.
/// </summary>
public static class AcademyUatEnvironmentProvisioner
{
    // ── Well-Known Deterministic UAT Identifiers ──
    public static readonly Guid UatTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public const string UatTenantCode = "HILAL";
    public const string UatTenantName = "Al-Hilal Academy Non-Prod";

    public static readonly Guid BranchRiyadhId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    public static readonly Guid BranchJeddahId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    public static readonly Guid FootballSportId = SportsCoreDevDataSeeder.FootballId;
    public static readonly Guid SwimmingSportId = SportsCoreDevDataSeeder.SwimmingId;

    // Staff IDs
    public static readonly Guid HeadCoachStaffId = Guid.Parse(
        "12345678-0001-0000-0000-000000000001"
    );
    public static readonly Guid SwimCoachStaffId = Guid.Parse(
        "12345678-0002-0000-0000-000000000002"
    );
    public static readonly Guid ExpiredCoachStaffId = Guid.Parse(
        "12345678-0003-0000-0000-000000000003"
    );
    public static readonly Guid FrontDeskStaffId = Guid.Parse(
        "12345678-0004-0000-0000-000000000004"
    );
    public static readonly Guid BranchManagerStaffId = Guid.Parse(
        "12345678-0005-0000-0000-000000000005"
    );
    public static readonly Guid AcademyDirectorStaffId = Guid.Parse(
        "12345678-0006-0000-0000-000000000006"
    );

    // Contact IDs
    public static readonly Guid GuardianFahadContactId = Guid.Parse(
        "22222222-0001-0000-0000-000000000001"
    );
    public static readonly Guid AthleteTariqContactId = Guid.Parse(
        "22222222-0002-0000-0000-000000000002"
    );
    public static readonly Guid AthleteSaraContactId = Guid.Parse(
        "22222222-0003-0000-0000-000000000003"
    );
    public static readonly Guid AthleteKhaledContactId = Guid.Parse(
        "22222222-0004-0000-0000-000000000004"
    );

    // Academy Entity IDs
    public static readonly Guid SeasonId = Guid.Parse("33333333-0001-0000-0000-000000000001");
    public static readonly Guid FootballProgramId = Guid.Parse(
        "44444444-0001-0000-0000-000000000001"
    );
    public static readonly Guid SwimmingProgramId = Guid.Parse(
        "44444444-0002-0000-0000-000000000002"
    );
    public static readonly Guid LocationSchoolPitchId = Guid.Parse(
        "44444444-0003-0000-0000-000000000003"
    );
    public static readonly Guid LocationOlympicPoolId = Guid.Parse(
        "44444444-0004-0000-0000-000000000004"
    );

    public static readonly Guid OfferingFootballU10Id = Guid.Parse(
        "55555555-0001-0000-0000-000000000001"
    );
    public static readonly Guid OfferingSwimmingJuniorsId = Guid.Parse(
        "55555555-0002-0000-0000-000000000002"
    );

    public static readonly Guid GroupFootballFalconsId = Guid.Parse(
        "66666666-0001-0000-0000-000000000001"
    );
    public static readonly Guid GroupFootballEaglesId = Guid.Parse(
        "66666666-0002-0000-0000-000000000002"
    );
    public static readonly Guid GroupSwimmingDolphinsId = Guid.Parse(
        "66666666-0003-0000-0000-000000000003"
    );

    public static readonly Guid AthleteProfileTariqId = Guid.Parse(
        "77777777-0001-0000-0000-000000000001"
    );
    public static readonly Guid AthleteProfileSaraId = Guid.Parse(
        "77777777-0002-0000-0000-000000000002"
    );
    public static readonly Guid AthleteProfileKhaledId = Guid.Parse(
        "77777777-0003-0000-0000-000000000003"
    );

    public static readonly Guid EnrollmentTariqId = Guid.Parse(
        "88888888-0001-0000-0000-000000000001"
    );
    public static readonly Guid EnrollmentSaraId = Guid.Parse(
        "88888888-0002-0000-0000-000000000002"
    );
    public static readonly Guid TrialKhaledFootballId = Guid.Parse(
        "99999999-0001-0000-0000-000000000001"
    );

    public static async Task ProvisionAsync(
        IServiceProvider serviceProvider,
        CancellationToken ct = default,
        bool force = false
    )
    {
        var env = serviceProvider.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>();
        if (
            env != null
            && !env.IsDevelopment()
            && !env.EnvironmentName.Equals("Testing", StringComparison.OrdinalIgnoreCase)
            && !env.EnvironmentName.Equals("UAT", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new InvalidOperationException(
                $"Academy UAT provisioning is prohibited in environment '{env.EnvironmentName}'."
            );
        }

        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("AcademyUatProvisioner");

        // Fail-closed verification of actual approved non-production database identity
        await VerifyNonProductionDatabaseIdentityAsync(serviceProvider, logger, ct);

        // Ensure foundational Core and Identity schemas exist before querying or seeding
        using (var migrationScope = serviceProvider.CreateScope())
        {
            var coreCtx = migrationScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                migrationScope.ServiceProvider,
                coreCtx,
                ct
            );

            var idMigrationCtx =
                migrationScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                migrationScope.ServiceProvider,
                idMigrationCtx,
                ct
            );
        }

        if (!force)
        {
            using var probeScope = serviceProvider.CreateScope();
            var idCtx = probeScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var hasTenant = await idCtx
                .Tenants.IgnoreQueryFilters()
                .AnyAsync(t => t.Id == UatTenantId || t.Code == UatTenantCode, ct);
            if (hasTenant)
            {
                logger.LogInformation(
                    "Syncing PBAC permissions, branch operational scope grants, and HRMS links for UAT tenant..."
                );
                using (SeedingScope.Begin())
                {
                    await ExecuteRequiredStepAsync(
                        "Identity",
                        () => ProvisionIdentityAndPersonasAsync(serviceProvider, logger, ct),
                        logger
                    );
                    await ExecuteRequiredStepAsync(
                        "Entitlements",
                        () => ProvisionEntitlementsAsync(serviceProvider, logger, ct),
                        logger
                    );
                    await ExecuteRequiredStepAsync(
                        "Hrms",
                        () => ProvisionHrmsAsync(serviceProvider, logger, ct),
                        logger
                    );
                }
                logger.LogInformation(
                    "✅ [UAT-Provisioner] SCRIPE Academy UAT Environment is active and synced."
                );
                return;
            }
        }

        logger.LogInformation(
            "🚀 [UAT-Provisioner] Beginning SCRIPE Academy UAT Environment activation..."
        );

        using (SeedingScope.Begin())
        {
            await ExecuteRequiredStepAsync(
                "Core",
                () => ProvisionCoreSchemasAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Identity",
                () => ProvisionIdentityAndPersonasAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Entitlements",
                () => ProvisionEntitlementsAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "OrganizationCore",
                () => ProvisionOrganizationCoreAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "SportsCore",
                () => ProvisionSportsCoreAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Contacts",
                () => ProvisionContactsAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Hrms",
                () => ProvisionHrmsAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Academy",
                () => ProvisionAcademyDomainAsync(serviceProvider, logger, ct),
                logger
            );
            await ExecuteRequiredStepAsync(
                "Finance",
                () => ProvisionFinanceAsync(serviceProvider, logger, ct),
                logger
            );
        }

        logger.LogInformation(
            "✅ [UAT-Provisioner] SCRIPE Academy UAT Environment activation COMPLETE!"
        );
    }

    private static async Task VerifyNonProductionDatabaseIdentityAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var config = scope.ServiceProvider.GetService<IConfiguration>();

        if (!await context.Database.CanConnectAsync(ct))
        {
            throw new InvalidOperationException(
                "[UAT-Provisioner] Database connectivity check failed: unable to connect to the target database."
            );
        }

        var conn = context.Database.GetDbConnection();
        var connStr = (conn.ConnectionString ?? string.Empty).ToLowerInvariant();
        var host = (conn.DataSource ?? string.Empty).ToLowerInvariant();
        var dbName = (conn.Database ?? string.Empty).ToLowerInvariant();

        var isExplicitProd = config?.GetValue<bool?>("Database:IsProduction") ?? false;
        if (isExplicitProd)
        {
            throw new InvalidOperationException(
                "[UAT-Provisioner] Target database is explicitly configured as Production. Provisioning strictly prohibited."
            );
        }

        var prodIndicators = new[] { "prod.", ".prod", "-prod", "_prod", "/prod", "production" };
        var nonProdIndicators = new[]
        {
            "non-prod",
            "nonprod",
            "dev",
            "test",
            "staging",
            "uat",
            "localhost",
            "127.0.0.1",
        };

        bool hasProdIndicator = prodIndicators.Any(p =>
            host.Contains(p) || dbName.Contains(p) || connStr.Contains(p)
        );
        bool hasNonProdOverride = nonProdIndicators.Any(np =>
            host.Contains(np) || dbName.Contains(np) || connStr.Contains(np)
        );

        if (hasProdIndicator && !hasNonProdOverride)
        {
            throw new InvalidOperationException(
                $"[UAT-Provisioner] Target database identity appears to be Production (Host='{conn.DataSource}', Database='{conn.Database}'). Provisioning is strictly prohibited on production databases."
            );
        }

        bool isApprovedNonProd =
            host.Contains("localhost")
            || host.Contains("127.0.0.1")
            || host.Contains("(localdb)")
            || dbName.Contains("postgres")
            || dbName.Contains("uat")
            || dbName.Contains("dev")
            || dbName.Contains("test")
            || dbName.Contains("scripe_shared")
            || dbName.Contains("scripe_dev")
            || dbName.Contains("scripe_conv")
            || dbName.Contains("scripe_clean");

        if (!isApprovedNonProd)
        {
            throw new InvalidOperationException(
                $"[UAT-Provisioner] Target database '{conn.Database}' at host '{conn.DataSource}' is not recognized as an approved non-production database identity."
            );
        }

        logger.LogInformation(
            "🛡️ [UAT-Provisioner] Database identity verified as approved non-production: Host='{Host}', Database='{Database}'",
            conn.DataSource,
            conn.Database
        );
    }

    private static async Task ExecuteRequiredStepAsync(
        string name,
        Func<Task> action,
        ILogger logger
    )
    {
        logger.LogInformation(
            "  [UAT-Provisioner] --> Starting required step: {StepName}...",
            name
        );
        try
        {
            await action();
            logger.LogInformation(
                "  [UAT-Provisioner] <-- Required step '{StepName}' completed successfully.",
                name
            );
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "  [UAT-Provisioner] ❌ Required step '{StepName}' FAILED: {Message}",
                name,
                ex.Message
            );
            throw;
        }
    }

    private static async Task ProvisionCoreSchemasAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var coreContext = scope.ServiceProvider.GetService<CoreDbContext>();
        if (coreContext != null)
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                coreContext,
                ct
            );
            logger.LogInformation("  [Core] CoreDbContext migrations verified ✅");
        }
    }

    // ── 1. Identity & PBAC Personas ──
    private static async Task ProvisionIdentityAndPersonasAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync Identity");
        }
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var passwordHash = hasher.Hash(DevSeedConstants.DefaultPassword);

        // 1a. Ensure Tenant (lookup by ID or Code to stay idempotent)
        var tenant = await context
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == UatTenantId || t.Code == UatTenantCode, ct);
        if (tenant == null)
        {
            tenant = new Tenant
            {
                Id = UatTenantId,
                Code = UatTenantCode,
                Name = UatTenantName,
                CountryCode = "SA",
                TimeZone = "Asia/Riyadh",
                EditionName = "Enterprise",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-1),
            };
            await context.Tenants.AddAsync(tenant, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "  [Identity] Seeded UAT Tenant: {TenantId} ({TenantName})",
                tenant.Id,
                UatTenantName
            );
        }
        else if (tenant.Id != UatTenantId)
        {
            throw new InvalidOperationException(
                $"[UAT-Provisioner] Existing tenant code '{UatTenantCode}' has TenantId '{tenant.Id}' instead of expected '{UatTenantId}'."
            );
        }

        // 1b. Ensure Tenant Domains
        var domains = new[]
        {
            new { Domain = "hilal.localhost", IsPrimary = true },
            new { Domain = "hilal.admin.scripe.org", IsPrimary = false },
            new { Domain = "academy-uat.localhost", IsPrimary = false },
        };

        foreach (var d in domains)
        {
            if (
                !await context
                    .TenantDomains.IgnoreQueryFilters()
                    .AnyAsync(td => td.Domain == d.Domain, ct)
            )
            {
                await context.TenantDomains.AddAsync(
                    new TenantDomain
                    {
                        Id = Guid.NewGuid(),
                        TenantId = UatTenantId,
                        Domain = d.Domain,
                        Type = "auto",
                        IsPrimary = d.IsPrimary,
                        IsVerified = true,
                        VerificationToken = $"uat_{Guid.NewGuid():N}",
                        VerifiedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
        }
        await context.SaveChangesAsync(ct);

        // 1c. Ensure Tenant Settings
        var settings = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == UatTenantId, ct);
        if (settings == null)
        {
            await context.TenantSettings.AddAsync(
                new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    CompanyName = UatTenantName,
                    PrimaryColor = "#0D47A1",
                    SecondaryColor = "#1565C0",
                    LoginHeadline = "Al-Hilal Academy Operations",
                    LoginSubtitle = "Multi-Sport Athlete & Cohort Management",
                    MaxUsers = 100,
                    MaxRoles = 50,
                    PasswordMinLength = 8,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        // 1d. Sync all registered module permissions (Academy, OrganizationCore, SportsCore, DataTransfer, etc.) into Permissions pool
        var registeredProviders = scope
            .ServiceProvider.GetServices<IModulePermissionProvider>()
            .ToList();
        var fallbackProviders = new IModulePermissionProvider[]
        {
            new Academy.Infrastructure.Providers.AcademyPermissionProvider(),
            new OrganizationCore.Infrastructure.Providers.OrganizationCorePermissionProvider(),
        };
        var combinedPermDefs = registeredProviders
            .Concat(fallbackProviders)
            .SelectMany(p => p.GetPermissions())
            .GroupBy(d => $"{d.Resource}.{d.Action}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
        var existingPerms = await context.Permissions.ToListAsync(ct);
        var existingKeys = existingPerms.ToDictionary(
            p => $"{p.Resource}.{p.Action}".ToLowerInvariant(),
            StringComparer.OrdinalIgnoreCase
        );

        var newPerms = new List<Permission>();
        foreach (var def in combinedPermDefs)
        {
            var key = $"{def.Resource}.{def.Action}".ToLowerInvariant();
            if (!existingKeys.ContainsKey(key))
            {
                var newP = new Permission
                {
                    Id = Guid.NewGuid(),
                    Resource = def.Resource,
                    Action = def.Action,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    DescriptionEn = def.DescriptionEn,
                    DescriptionAr = def.DescriptionAr,
                    Category = def.Category ?? "Management",
                    RequiredModule = def.RequiredModule ?? "Core",
                    RequiredFeature = def.RequiredModule == "Academy" ? "Academy.Enabled" : null,
                    PlatformOnly = def.PlatformOnly,
                    CreatedAt = DateTime.UtcNow,
                };
                newPerms.Add(newP);
                existingPerms.Add(newP);
                existingKeys[key] = newP;
            }
        }
        if (newPerms.Count > 0)
        {
            await context.Permissions.AddRangeAsync(newPerms, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "  [Identity] Seeded {Count} missing module permissions into Permissions table",
                newPerms.Count
            );
        }

        // 1d. Ensure Platform Super User (resolved dynamically; never via a hardcoded seed GUID)
        var superUser = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    !a.IsDeleted
                    && a.TenantId == null
                    && (
                        a.Username == InternalTenantConstants.PlatformSuperUsername
                        || a.Email == InternalTenantConstants.PlatformSuperUserEmail
                        || a.Email == "superadmin@scripe-dev.local"
                        || (a.IsSuperUser && a.IsProtected)
                    ),
                ct
            );
        if (superUser == null)
        {
            superUser = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = InternalTenantConstants.PlatformSuperUsername,
                Email = InternalTenantConstants.PlatformSuperUserEmail,
                FirstName = "Platform",
                LastName = "SuperUser",
                PasswordHash = passwordHash,
                TenantId = null,
                IsSuperUser = true,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow,
            };
            await context.Users.AddAsync(superUser, ct);
            await context.SaveChangesAsync(ct);
        }
        // If superUser already exists, NEVER overwrite its password, active status, or account state.

        var allPerms = existingPerms;
        var existingTenantPermIds = await context
            .Set<TenantPermission>()
            .IgnoreQueryFilters()
            .Where(tp => tp.TenantId == UatTenantId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToHashSetAsync(ct);

        var newTenantPerms = allPerms
            .Where(p => !p.PlatformOnly && !existingTenantPermIds.Contains(p.Id))
            .Select(p => new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = UatTenantId,
                PermissionId = p.Id,
                AssignedBy = superUser.Id,
                AssignedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            })
            .ToList();

        if (newTenantPerms.Count > 0)
        {
            await context.Set<TenantPermission>().AddRangeAsync(newTenantPerms, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "  [Identity] Added {Count} permissions to TenantPermission pool",
                newTenantPerms.Count
            );
        }

        // 1e. Ensure Roles for UAT
        var roleDefinitions = new[]
        {
            new
            {
                Code = "TENANT_SUPER_USER",
                NameEn = "Tenant Super User",
                NameAr = "مدير المستأجر الأعلى",
                Priority = 10,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.TenantOwner,
                NameEn = "Academy Owner",
                NameAr = "مالك الأكاديمية",
                Priority = 20,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.AcademyDirector,
                NameEn = "Academy Director",
                NameAr = "مدير الأكاديمية",
                Priority = 30,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.AcademyUser,
                NameEn = "Branch Manager",
                NameAr = "مدير الفرع",
                Priority = 40,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.HeadCoach,
                NameEn = "Head Coach",
                NameAr = "المدرب الرئيسي",
                Priority = 50,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.Coach,
                NameEn = "Coach",
                NameAr = "مدرب",
                Priority = 60,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.SpecialistStaff,
                NameEn = "Front Desk / Specialist Staff",
                NameAr = "موظف الاستقبال والمختص",
                Priority = 70,
            },
            new
            {
                Code = AcademyRoleTemplateCatalog.FinanceOperator,
                NameEn = "Finance Operator",
                NameAr = "مسؤول المالية",
                Priority = 80,
            },
            new
            {
                Code = "AUDITOR",
                NameEn = "Read-Only Auditor",
                NameAr = "مدقق حسابات",
                Priority = 90,
            },
        };

        var roleMap = new Dictionary<string, Role>(StringComparer.OrdinalIgnoreCase);
        foreach (var rdef in roleDefinitions)
        {
            var role = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.TenantId == UatTenantId && r.Code == rdef.Code, ct);

            if (role == null)
            {
                role = new Role
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    Code = rdef.Code,
                    NameEn = rdef.NameEn,
                    NameAr = rdef.NameAr,
                    Priority = rdef.Priority,
                    IsSystem = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.Roles.AddAsync(role, ct);
                await context.SaveChangesAsync(ct);
            }
            roleMap[rdef.Code] = role;
        }

        // Grant role permissions
        var permMap = allPerms.ToDictionary(
            p => $"{p.Resource}.{p.Action}".ToLowerInvariant(),
            p => p
        );
        foreach (var (roleCode, role) in roleMap)
        {
            var existingRolePermIds = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id && !rp.IsDeleted)
                .Select(rp => rp.PermissionId)
                .ToHashSetAsync(ct);

            List<Permission> permsToAssign;
            if (
                roleCode == "TENANT_SUPER_USER"
                || roleCode == AcademyRoleTemplateCatalog.TenantOwner
            )
            {
                permsToAssign = allPerms.Where(p => !p.PlatformOnly).ToList();
            }
            else if (roleCode == "AUDITOR")
            {
                permsToAssign = allPerms
                    .Where(p =>
                        !p.PlatformOnly
                        && (
                            p.Action == "view"
                            || p.Action == "view_details"
                            || p.Action == "view-all"
                        )
                    )
                    .ToList();
            }
            else if (
                AcademyRoleTemplateCatalog.RolePermissions.TryGetValue(
                    roleCode,
                    out var allowedKeys
                )
            )
            {
                var effectiveKeys = new HashSet<string>(
                    allowedKeys,
                    StringComparer.OrdinalIgnoreCase
                )
                {
                    "sports-core.sports.view",
                };
                if (
                    string.Equals(
                        roleCode,
                        AcademyRoleTemplateCatalog.AcademyDirector,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    effectiveKeys.Add("branches.scope-override");
                    effectiveKeys.Add("academy-enrollments.override");
                    effectiveKeys.Add("datatransfer.jobs.view");
                    effectiveKeys.Add("datatransfer.jobs.manage");
                    effectiveKeys.Add("datatransfer.presets.view");
                    effectiveKeys.Add("datatransfer.presets.manage");
                }
                else if (
                    string.Equals(
                        roleCode,
                        AcademyRoleTemplateCatalog.AcademyUser,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    effectiveKeys.Add("datatransfer.jobs.view");
                    effectiveKeys.Add("datatransfer.jobs.manage");
                    effectiveKeys.Add("datatransfer.presets.view");
                    effectiveKeys.Add("datatransfer.presets.manage");
                }

                permsToAssign = effectiveKeys
                    .Where(k => permMap.ContainsKey(k.ToLowerInvariant()))
                    .Select(k => permMap[k.ToLowerInvariant()])
                    .ToList();
            }
            else
            {
                permsToAssign = new List<Permission>();
            }

            var newRolePerms = permsToAssign
                .Where(p => !existingRolePermIds.Contains(p.Id))
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = p.Id,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                })
                .ToList();

            if (newRolePerms.Count > 0)
            {
                await context.Set<RolePermission>().AddRangeAsync(newRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // 1f. Ensure SYSTEM_SUPER_USER role on superadmin
        var sysSuperRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_USER", ct);
        if (sysSuperRole != null)
        {
            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == superUser.Id && ar.RoleId == sysSuperRole.Id, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = superUser.Id,
                        RoleId = sysSuperRole.Id,
                        TenantId = null,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }

        // 1g. Ensure 8 PBAC Personas for UAT (All with password: DevSeedConstants.DefaultPassword = "P@ssw0rd")
        var userPersonas = new[]
        {
            new
            {
                Username = "uat.tenantuser",
                Email = "uat.tenantadmin@hilal.local",
                First = "Hamad",
                Last = "Al-Qarni",
                RoleCode = "TENANT_SUPER_USER",
            },
            new
            {
                Username = "uat.academydirector",
                Email = "uat.academydirector@hilal.local",
                First = "Sultan",
                Last = "Al-Harbi",
                RoleCode = AcademyRoleTemplateCatalog.AcademyDirector,
            },
            new
            {
                Username = "uat.branchmanager",
                Email = "uat.branchmanager@hilal.local",
                First = "Saud",
                Last = "Al-Otaibi",
                RoleCode = AcademyRoleTemplateCatalog.AcademyUser,
            },
            new
            {
                Username = "uat.coach",
                Email = "uat.coach@hilal.local",
                First = "Tarek",
                Last = "El-Sayed",
                RoleCode = AcademyRoleTemplateCatalog.HeadCoach,
            },
            new
            {
                Username = "uat.swimcoach",
                Email = "uat.swimcoach@hilal.local",
                First = "Ziad",
                Last = "Mostafa",
                RoleCode = AcademyRoleTemplateCatalog.Coach,
            },
            new
            {
                Username = "uat.frontdesk",
                Email = "uat.frontdesk@hilal.local",
                First = "Mona",
                Last = "Salem",
                RoleCode = AcademyRoleTemplateCatalog.SpecialistStaff,
            },
            new
            {
                Username = "uat.finance",
                Email = "uat.finance@hilal.local",
                First = "Bassem",
                Last = "Kamal",
                RoleCode = AcademyRoleTemplateCatalog.FinanceOperator,
            },
            new
            {
                Username = "uat.auditor",
                Email = "uat.auditor@hilal.local",
                First = "Nouf",
                Last = "Al-Dossary",
                RoleCode = "AUDITOR",
            },
        };

        foreach (var p in userPersonas)
        {
            var user = await context
                .Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a => a.TenantId == UatTenantId && a.Username == p.Username,
                    ct
                );

            if (user == null)
            {
                user = new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    Username = p.Username,
                    Email = p.Email,
                    FirstName = p.First,
                    LastName = p.Last,
                    PasswordHash = passwordHash,
                    IsActive = true,
                    IsAccountActivated = true,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.Users.AddAsync(user, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                // Preserve existing user passwords on fixture reruns
                user.IsActive = true;
                user.IsAccountActivated = true;
                await context.SaveChangesAsync(ct);
            }

            if (roleMap.TryGetValue(p.RoleCode, out var assignedRole))
            {
                var hasRole = await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == user.Id && ar.RoleId == assignedRole.Id, ct);
                if (!hasRole)
                {
                    await context.UserRoles.AddAsync(
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = user.Id,
                            RoleId = assignedRole.Id,
                            TenantId = UatTenantId,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                    await context.SaveChangesAsync(ct);
                }
            }

            // Seed explicit branch operational scope grants for branch-scoped personas (never grant branches.scope-override)
            var grantedBranchIds = p.Username switch
            {
                "uat.branchmanager" => new[] { BranchRiyadhId },
                "uat.frontdesk" => new[] { BranchRiyadhId },
                "uat.coach" => new[] { BranchRiyadhId },
                "uat.swimcoach" => new[] { BranchJeddahId },
                "uat.finance" => new[] { BranchRiyadhId, BranchJeddahId },
                "uat.auditor" => new[] { BranchRiyadhId, BranchJeddahId },
                _ => Array.Empty<Guid>(),
            };

            foreach (var branchId in grantedBranchIds)
            {
                var hasBranchGrant = await context
                    .OperationalScopeGrants.IgnoreQueryFilters()
                    .AnyAsync(
                        g =>
                            g.TenantId == UatTenantId
                            && g.UserId == user.Id
                            && g.TargetKind == OperationalScopeTargetKind.Branch
                            && g.TargetId == branchId
                            && !g.IsDeleted
                            && !g.IsRevoked,
                        ct
                    );

                if (!hasBranchGrant)
                {
                    await context.OperationalScopeGrants.AddAsync(
                        new OperationalScopeGrant
                        {
                            Id = Guid.NewGuid(),
                            TenantId = UatTenantId,
                            UserId = user.Id,
                            TargetKind = OperationalScopeTargetKind.Branch,
                            TargetId = branchId,
                            GrantedAt = DateTime.UtcNow,
                            ExpiresAt = null,
                            Reason = "Academy UAT persona branch operational scope grant",
                            GrantedByUserId = superUser.Id,
                            IsRevoked = false,
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                    await context.SaveChangesAsync(ct);
                }
            }
        }

        // 1h. Ensure End-User Guardian Account
        var guardianUser = await context
            .CustomerAccounts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                u => u.TenantId == UatTenantId && u.Username == "uat.guardian",
                ct
            );
        if (guardianUser == null)
        {
            guardianUser = new CustomerAccount
            {
                Id = Guid.NewGuid(),
                TenantId = UatTenantId,
                Username = "uat.guardian",
                Email = "fahad.mansour@hilal.local",
                FirstName = "Fahad",
                LastName = "Al-Mansour",
                PhoneNumber = "+966500000001",
                PasswordHash = passwordHash,
                IsEmailVerified = true,
                CreatedAt = DateTime.UtcNow,
            };
            await context.CustomerAccounts.AddAsync(guardianUser, ct);
            await context.SaveChangesAsync(ct);
        }

        // 1i. Ensure Workspaces and Menu Items from all providers are synced into the Identity database
        var menuProviders = scope.ServiceProvider.GetServices<IModuleMenuProvider>().ToList();
        if (menuProviders.Count > 0)
        {
            await WorkspaceSeeder.SyncAsync(context, menuProviders, logger, ct);
            await MenuItemSeeder.SyncFromProvidersAsync(context, menuProviders, logger, ct);
            logger.LogInformation(
                "  [Identity] Synced {Count} workspace/menu provider(s) into database ✅",
                menuProviders.Count
            );
        }

        var cache = sp.GetService<Core.Application.Abstractions.IUserPermissionCache>();
        cache?.InvalidateAll();

        logger.LogInformation("  [Identity] Seeded all 8 PBAC Personas for UAT successfully ✅");
    }

    // ── 2. Entitlements (Academy.Enabled = true, Venue.Enabled = false) ──
    private static async Task ProvisionEntitlementsAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            using var scope = sp.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

            try
            {
                await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                    scope.ServiceProvider,
                    context,
                    ct
                );
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Failed applying Entitlements migrations, proceeding with caution."
                );
            }

            // Ensure active subscription
            var allEditions = await context.Editions.IgnoreQueryFilters().ToListAsync(ct);
            var edition =
                allEditions.FirstOrDefault(e =>
                    e.Name.Contains("enterprise", StringComparison.OrdinalIgnoreCase)
                )
                ?? allEditions.FirstOrDefault(e =>
                    e.Name.Contains("pro", StringComparison.OrdinalIgnoreCase)
                )
                ?? allEditions.FirstOrDefault();

            if (edition == null)
            {
                edition = new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = "Enterprise",
                    DisplayNameEn = "Enterprise Edition",
                    DisplayNameAr = "باقة المؤسسات",
                    IsSystem = true,
                    TierLevel = 10,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.Editions.AddAsync(edition, ct);
                await context.SaveChangesAsync(ct);
                logger.LogInformation("  [Entitlements] Created Enterprise edition for UAT.");
            }

            var sub = await context
                .TenantSubscriptions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.TenantId == UatTenantId, ct);
            if (sub == null)
            {
                await context.TenantSubscriptions.AddAsync(
                    new TenantSubscription
                    {
                        Id = Guid.NewGuid(),
                        TenantId = UatTenantId,
                        EditionId = edition.Id,
                        Type = SubscriptionType.Yearly,
                        Status = SubscriptionStatus.Active,
                        StartDate = DateTime.UtcNow.AddMonths(-3),
                        EndDate = DateTime.UtcNow.AddYears(1),
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }

            // Ensure Feature Overrides & numeric quota metadata
            var features = await context.Features.IgnoreQueryFilters().ToListAsync(ct);
            var overridesToSet = new Dictionary<
                string,
                (string Value, FeatureValueType ValueType, string Module)
            >
            {
                ["Academy.Enabled"] = ("true", FeatureValueType.Boolean, "Academy"),
                ["Venue.Enabled"] = ("false", FeatureValueType.Boolean, "Venue"),
                ["SportsCore.Enabled"] = ("true", FeatureValueType.Boolean, "SportsCore"),
                ["DataTransfer.Access"] = ("true", FeatureValueType.Boolean, "DataTransfer"),
                ["Identity.Require2FA"] = ("false", FeatureValueType.Boolean, "Identity"),
                ["Academy.MaxAthletes"] = ("500", FeatureValueType.Numeric, "Academy"),
                ["Academy.MaxPrograms"] = ("50", FeatureValueType.Numeric, "Academy"),
                ["Academy.MaxTrainingGroups"] = ("50", FeatureValueType.Numeric, "Academy"),
            };

            foreach (var (featureName, spec) in overridesToSet)
            {
                var feat = features.FirstOrDefault(f =>
                    f.Name.Equals(featureName, StringComparison.OrdinalIgnoreCase)
                );
                if (feat == null)
                {
                    feat = new Feature
                    {
                        Id = Guid.NewGuid(),
                        Name = featureName,
                        DisplayNameEn = featureName,
                        DisplayNameAr = featureName,
                        ValueType = spec.ValueType,
                        DefaultValue = spec.Value,
                        Module = spec.Module,
                        IsSystem = true,
                        IsActive = true,
                        IsVisibleInUI = true,
                    };
                    await context.Features.AddAsync(feat, ct);
                    await context.SaveChangesAsync(ct);
                    features.Add(feat);
                }
                else if (feat.ValueType != spec.ValueType)
                {
                    feat.ValueType = spec.ValueType;
                    await context.SaveChangesAsync(ct);
                }

                var existingOverride = await context
                    .TenantFeatureOverrides.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        o => o.TenantId == UatTenantId && o.FeatureId == feat.Id,
                        ct
                    );

                if (existingOverride == null)
                {
                    await context.TenantFeatureOverrides.AddAsync(
                        new TenantFeatureOverride
                        {
                            Id = Guid.NewGuid(),
                            TenantId = UatTenantId,
                            FeatureId = feat.Id,
                            Value = spec.Value,
                            Reason = "SCRIPE Academy Non-Prod UAT Environment Gate",
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                }
                else
                {
                    existingOverride.Value = spec.Value;
                }
            }
            await context.SaveChangesAsync(ct);

            var featureCache = sp.GetService<IFeatureCache>();
            featureCache?.InvalidateTenant(UatTenantId);
            featureCache?.InvalidateAll();

            logger.LogInformation(
                "  [Entitlements] Academy.Enabled=true, Venue.Enabled=false set for UAT ✅"
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "  [Entitlements] Non-critical entitlements table setup deferred: {Message}",
                ex.Message
            );
        }
    }

    // ── 3. OrganizationCore (Two Branches: Riyadh & Jeddah) ──
    private static async Task ProvisionOrganizationCoreAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync OrganizationCore");
        }

        var le = await context
            .LegalEntities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.TenantId == UatTenantId, ct);
        if (le == null)
        {
            le = new LegalEntity
            {
                Id = Guid.NewGuid(),
                TenantId = UatTenantId,
                Name = "Al-Hilal Sports Company LLC",
                Country = "SA",
                RegistrationNumber = "CR-1010-UAT-9988",
                CreatedAt = DateTime.UtcNow,
            };
            await context.LegalEntities.AddAsync(le, ct);
            await context.SaveChangesAsync(ct);
        }

        var bu = await context
            .BusinessUnits.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.TenantId == UatTenantId, ct);
        if (bu == null)
        {
            bu = new BusinessUnit
            {
                Id = Guid.NewGuid(),
                TenantId = UatTenantId,
                LegalEntityId = le.Id,
                Name = "Academy & Youth Sports Operations",
                CreatedAt = DateTime.UtcNow,
            };
            await context.BusinessUnits.AddAsync(bu, ct);
            await context.SaveChangesAsync(ct);
        }

        // Branch A: Riyadh
        var branchRiyadh = await context
            .Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == BranchRiyadhId, ct);
        if (branchRiyadh == null)
        {
            await context.Branches.AddAsync(
                new Branch
                {
                    Id = BranchRiyadhId,
                    TenantId = UatTenantId,
                    BusinessUnitId = bu.Id,
                    Name = "Riyadh Main Campus",
                    TimeZone = "Asia/Riyadh",
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // Branch B: Jeddah
        var branchJeddah = await context
            .Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == BranchJeddahId, ct);
        if (branchJeddah == null)
        {
            await context.Branches.AddAsync(
                new Branch
                {
                    Id = BranchJeddahId,
                    TenantId = UatTenantId,
                    BusinessUnitId = bu.Id,
                    Name = "Jeddah Satellite Branch",
                    TimeZone = "Asia/Riyadh",
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("  [OrganizationCore] Riyadh and Jeddah branches configured ✅");
    }

    // ── 4. SportsCore (Canonical Sports & Coach Qualifications) ──
    private static async Task ProvisionSportsCoreAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SportsCoreDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync SportsCore");
        }

        // Canonical Sports (targeted Football & Swimming to avoid redundant connection pooler round-trips)
        var football = await context
            .Sports.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == FootballSportId, ct);
        if (football == null)
        {
            await context.Sports.AddAsync(
                new Sport
                {
                    Id = FootballSportId,
                    Code = "FOOTBALL",
                    NameEn = "Football (Soccer)",
                    NameAr = "كرة القدم",
                    DescriptionEn = "Association football and futsal programs",
                    DescriptionAr = "برامج كرة القدم وكرة الصالات",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        var swimming = await context
            .Sports.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == SwimmingSportId, ct);
        if (swimming == null)
        {
            await context.Sports.AddAsync(
                new Sport
                {
                    Id = SwimmingSportId,
                    Code = "SWIMMING",
                    NameEn = "Swimming",
                    NameAr = "السباحة",
                    DescriptionEn = "Aquatic stroke development, endurance and squad training",
                    DescriptionAr = "تطوير سباحة الحركات والتحمل وتدريب الفرق",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
        await context.SaveChangesAsync(ct);

        // Coach Qualifications (CoachSportProfile)
        // 1. Head Coach (Football - Valid until 2028)
        var headCoachProfile = await context
            .CoachSportProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                c => c.StaffMemberId == HeadCoachStaffId && c.SportId == FootballSportId,
                ct
            );
        if (headCoachProfile == null)
        {
            await context.CoachSportProfiles.AddAsync(
                new CoachSportProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    StaffMemberId = HeadCoachStaffId,
                    SportId = FootballSportId,
                    LicenseNumber = "UEFA-PRO-2026-001",
                    QualificationLevel = "A - Professional",
                    LicenseExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2)),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // 2. Swimming Coach (Swimming - Valid until 2028)
        var swimCoachProfile = await context
            .CoachSportProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                c => c.StaffMemberId == SwimCoachStaffId && c.SportId == SwimmingSportId,
                ct
            );
        if (swimCoachProfile == null)
        {
            await context.CoachSportProfiles.AddAsync(
                new CoachSportProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    StaffMemberId = SwimCoachStaffId,
                    SportId = SwimmingSportId,
                    LicenseNumber = "FINA-COACH-2026-002",
                    QualificationLevel = "Level 2 Aquatic Coach",
                    LicenseExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2)),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // 3. Expired Coach (Football - Expired 2025, for negative testing)
        var expiredCoachProfile = await context
            .CoachSportProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                c => c.StaffMemberId == ExpiredCoachStaffId && c.SportId == FootballSportId,
                ct
            );
        if (expiredCoachProfile == null)
        {
            await context.CoachSportProfiles.AddAsync(
                new CoachSportProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    StaffMemberId = ExpiredCoachStaffId,
                    SportId = FootballSportId,
                    LicenseNumber = "UEFA-B-EXPIRED",
                    QualificationLevel = "B - Grassroots",
                    LicenseExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // Athlete Profiles
        var athletes = new[]
        {
            new { Id = AthleteProfileTariqId, ContactId = AthleteTariqContactId },
            new { Id = AthleteProfileSaraId, ContactId = AthleteSaraContactId },
            new { Id = AthleteProfileKhaledId, ContactId = AthleteKhaledContactId },
        };

        foreach (var a in athletes)
        {
            if (
                !await context
                    .AthleteProfiles.IgnoreQueryFilters()
                    .AnyAsync(ap => ap.Id == a.Id, ct)
            )
            {
                await context.AthleteProfiles.AddAsync(
                    new AthleteProfile
                    {
                        Id = a.Id,
                        TenantId = UatTenantId,
                        ContactId = a.ContactId,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "  [SportsCore] Sports, coach profiles, and athlete profiles configured ✅"
        );
    }

    // ── 5. Contacts (Guardians, Children, Adult Athlete) ──
    private static async Task ProvisionContactsAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync Contacts");
        }

        // Guardian: Fahad Al-Mansour
        await EnsureContactPersonAsync(
            context,
            GuardianFahadContactId,
            "Fahad Al-Mansour / فهد المنصور",
            "Fahad",
            "Al-Mansour",
            new DateTime(1980, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            "+966500000001",
            "fahad.mansour@hilal.local",
            ct
        );

        // Child 1: Tariq Al-Mansour (10yo - Football)
        await EnsureContactPersonAsync(
            context,
            AthleteTariqContactId,
            "Tariq Al-Mansour / طارق المنصور",
            "Tariq",
            "Al-Mansour",
            new DateTime(2016, 4, 12, 0, 0, 0, DateTimeKind.Utc),
            isMinor: true,
            null,
            null,
            ct
        );

        // Child 2: Sara Al-Mansour (8yo - Swimming)
        await EnsureContactPersonAsync(
            context,
            AthleteSaraContactId,
            "Sara Al-Mansour / سارة المنصور",
            "Sara",
            "Al-Mansour",
            new DateTime(2018, 8, 20, 0, 0, 0, DateTimeKind.Utc),
            isMinor: true,
            null,
            null,
            ct
        );

        // Adult: Khaled Omar (28yo - Adult self-payer)
        await EnsureContactPersonAsync(
            context,
            AthleteKhaledContactId,
            "Khaled Omar / خالد عمر",
            "Khaled",
            "Omar",
            new DateTime(1998, 2, 15, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            "+966555555555",
            "khaled.omar@hilal.local",
            ct
        );

        // Guardian Relationships (Fahad -> Tariq, Fahad -> Sara)
        if (
            !await context
                .ContactRelationships.IgnoreQueryFilters()
                .AnyAsync(
                    r =>
                        r.SourceContactId == GuardianFahadContactId
                        && r.TargetContactId == AthleteTariqContactId,
                    ct
                )
        )
        {
            await context.ContactRelationships.AddAsync(
                new ContactRelationship
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    SourceContactId = GuardianFahadContactId,
                    TargetContactId = AthleteTariqContactId,
                    RelationshipType = ContactRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow.AddMonths(-12),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        if (
            !await context
                .ContactRelationships.IgnoreQueryFilters()
                .AnyAsync(
                    r =>
                        r.SourceContactId == GuardianFahadContactId
                        && r.TargetContactId == AthleteSaraContactId,
                    ct
                )
        )
        {
            await context.ContactRelationships.AddAsync(
                new ContactRelationship
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    SourceContactId = GuardianFahadContactId,
                    TargetContactId = AthleteSaraContactId,
                    RelationshipType = ContactRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow.AddMonths(-12),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "  [Contacts] Guardians, siblings, and family relationships established ✅"
        );
    }

    private static async Task EnsureContactPersonAsync(
        ContactsDbContext context,
        Guid contactId,
        string display,
        string given,
        string family,
        DateTime dob,
        bool isMinor,
        string? phone,
        string? email,
        CancellationToken ct
    )
    {
        var contact = await context
            .Contacts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == contactId, ct);
        if (contact == null)
        {
            contact = new Contact
            {
                Id = contactId,
                TenantId = UatTenantId,
                Type = ContactType.Person,
                DisplayName = display,
                CreatedAt = DateTime.UtcNow.AddMonths(-12),
            };
            await context.Contacts.AddAsync(contact, ct);
        }

        var person = await context
            .PersonProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.ContactId == contactId, ct);
        if (person == null)
        {
            person = new PersonProfile
            {
                Id = Guid.NewGuid(),
                TenantId = UatTenantId,
                ContactId = contactId,
                GivenName = given,
                FamilyName = family,
                FullName = $"{given} {family}",
                DateOfBirth = dob,
                IsMinor = isMinor,
                CreatedAt = DateTime.UtcNow.AddMonths(-12),
            };
            await context.PersonProfiles.AddAsync(person, ct);
        }

        if (!string.IsNullOrEmpty(phone))
        {
            if (
                !await context
                    .ContactPoints.IgnoreQueryFilters()
                    .AnyAsync(c => c.ContactId == contactId && c.Value == phone, ct)
            )
            {
                await context.ContactPoints.AddAsync(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = UatTenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Phone,
                        Value = phone,
                        IsPrimary = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
        }

        if (!string.IsNullOrEmpty(email))
        {
            if (
                !await context
                    .ContactPoints.IgnoreQueryFilters()
                    .AnyAsync(c => c.ContactId == contactId && c.Value == email, ct)
            )
            {
                await context.ContactPoints.AddAsync(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = UatTenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Email,
                        Value = email,
                        IsPrimary = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
        }
    }

    // ── 6. HRMS (Staff Members for Coaches and Users) ──
    private static async Task ProvisionHrmsAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
        var idCtx = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync Hrms");
        }

        var usersByUsername = (
            await idCtx
                .Users.IgnoreQueryFilters()
                .Where(a => a.TenantId == UatTenantId && !a.IsDeleted)
                .Select(a => new { a.Id, a.Username })
                .ToListAsync(ct)
        ).ToDictionary(a => a.Username, a => a.Id, StringComparer.OrdinalIgnoreCase);

        var staff = new[]
        {
            new
            {
                Id = HeadCoachStaffId,
                First = "Tarek",
                Last = "El-Sayed",
                Job = "Head Coach",
                Email = "tarek.coach@hilal.local",
                Username = (string?)"uat.coach",
                Branches = new[] { BranchRiyadhId },
            },
            new
            {
                Id = SwimCoachStaffId,
                First = "Ziad",
                Last = "Mostafa",
                Job = "Swimming Coach",
                Email = "ziad.coach@hilal.local",
                Username = (string?)"uat.swimcoach",
                Branches = new[] { BranchJeddahId },
            },
            new
            {
                Id = ExpiredCoachStaffId,
                First = "Yasser",
                Last = "Nader",
                Job = "Assistant Coach",
                Email = "yasser.coach@hilal.local",
                Username = (string?)null,
                Branches = Array.Empty<Guid>(),
            },
            new
            {
                Id = FrontDeskStaffId,
                First = "Mona",
                Last = "Salem",
                Job = "Front Desk Officer",
                Email = "mona.frontdesk@hilal.local",
                Username = (string?)"uat.frontdesk",
                Branches = new[] { BranchRiyadhId },
            },
            new
            {
                Id = BranchManagerStaffId,
                First = "Saud",
                Last = "Al-Otaibi",
                Job = "Branch Manager",
                Email = "saud.manager@hilal.local",
                Username = (string?)"uat.branchmanager",
                Branches = new[] { BranchRiyadhId },
            },
            new
            {
                Id = AcademyDirectorStaffId,
                First = "Sultan",
                Last = "Al-Harbi",
                Job = "Academy Director",
                Email = "sultan.director@hilal.local",
                Username = (string?)"uat.academydirector",
                Branches = new[] { BranchRiyadhId, BranchJeddahId },
            },
        };

        foreach (var s in staff)
        {
            Guid? linkedUserId =
                s.Username != null && usersByUsername.TryGetValue(s.Username, out var userId)
                    ? userId
                    : null;

            var member = await context
                .StaffMembers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(sm => sm.Id == s.Id, ct);
            if (member == null)
            {
                await context.StaffMembers.AddAsync(
                    new StaffMember
                    {
                        Id = s.Id,
                        TenantId = UatTenantId,
                        IdentityUserId = linkedUserId,
                        FirstName = s.First,
                        LastName = s.Last,
                        JobTitle = s.Job,
                        Email = s.Email,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
            else if (member.IdentityUserId != linkedUserId)
            {
                member.IdentityUserId = linkedUserId;
            }

            var staffIdStr = s.Id.ToString("D");
            foreach (var branchId in s.Branches)
            {
                var branchIdStr = branchId.ToString("D");
                var hasAssignment = await context
                    .StaffAssignments.IgnoreQueryFilters()
                    .AnyAsync(
                        a =>
                            a.TenantId == UatTenantId
                            && a.StaffMemberId == staffIdStr
                            && a.OrganizationUnitId == branchIdStr
                            && !a.IsDeleted
                            && a.ValidTo == null,
                        ct
                    );

                if (!hasAssignment)
                {
                    await context.StaffAssignments.AddAsync(
                        new StaffAssignment
                        {
                            Id = Guid.NewGuid(),
                            TenantId = UatTenantId,
                            StaffMemberId = staffIdStr,
                            OrganizationUnitId = branchIdStr,
                            AssignmentType = "Branch",
                            ValidFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                            ValidTo = null,
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                }
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "  [HRMS] Staff members, IdentityUserId links, and branch assignments registered ✅"
        );
    }

    // ── 7. Academy Domain (Seasons, Programs, Offerings, Groups, Enrollments) ──
    private static async Task ProvisionAcademyDomainAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AcademyDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync Academy");
        }

        // 7a. Season
        var season = await context
            .Seasons.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == SeasonId, ct);
        if (season == null)
        {
            season = new AcademySeason
            {
                Id = SeasonId,
                TenantId = UatTenantId,
                NameEn = "Season 2026/2027",
                NameAr = "موسم 2026/2027",
                StartDate = new DateOnly(2026, 9, 1),
                EndDate = new DateOnly(2027, 6, 30),
                Status = SeasonStatus.Active,
                CreatedAt = DateTime.UtcNow,
            };
            await context.Seasons.AddAsync(season, ct);
            await context.SaveChangesAsync(ct);
        }

        // 7b. External Locations
        var locPitch = await context
            .ExternalLocations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.Id == LocationSchoolPitchId, ct);
        if (locPitch == null)
        {
            await context.ExternalLocations.AddAsync(
                new ExternalLocation
                {
                    Id = LocationSchoolPitchId,
                    TenantId = UatTenantId,
                    BranchId = BranchRiyadhId,
                    NameEn = "Al-Amal School Pitch",
                    NameAr = "ملعب مدرسة الأمل",
                    Address = "King Fahd Rd, Riyadh",
                    ContactName = "Coach Khaled",
                    ContactPhone = "+966501112233",
                    AvailabilityDisclaimer = "Externally managed - availability unverified",
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        var locPool = await context
            .ExternalLocations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.Id == LocationOlympicPoolId, ct);
        if (locPool == null)
        {
            await context.ExternalLocations.AddAsync(
                new ExternalLocation
                {
                    Id = LocationOlympicPoolId,
                    TenantId = UatTenantId,
                    BranchId = BranchJeddahId,
                    NameEn = "Al-Shati Olympic Pool",
                    NameAr = "مسبح الشاطئ الأولمبي",
                    Address = "Corniche Rd, Jeddah",
                    ContactName = "Captain Omar",
                    ContactPhone = "+966502223344",
                    AvailabilityDisclaimer = "Externally managed - availability unverified",
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
        await context.SaveChangesAsync(ct);

        // 7c. Programs
        var progFootball = await context
            .Programs.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == FootballProgramId, ct);
        if (progFootball == null)
        {
            await context.Programs.AddAsync(
                new AcademyProgram
                {
                    Id = FootballProgramId,
                    TenantId = UatTenantId,
                    SportId = FootballSportId,
                    Code = "YOUTH-FB",
                    NameEn = "Youth Football Development",
                    NameAr = "تطوير كرة القدم للناشئين",
                    DescriptionEn =
                        "Core football skills and competitive match play for U10-U12 athletes.",
                    DescriptionAr = "مهارات كرة القدم الأساسية والمباريات التنافسية للناشئين.",
                    MinAge = 6,
                    MaxAge = 12,
                    Level = ProgramLevel.Intermediate,
                    GenderCriteria = GenderCriteria.Mixed,
                    Status = ProgramStatus.Published,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        var progSwimming = await context
            .Programs.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == SwimmingProgramId, ct);
        if (progSwimming == null)
        {
            await context.Programs.AddAsync(
                new AcademyProgram
                {
                    Id = SwimmingProgramId,
                    TenantId = UatTenantId,
                    SportId = SwimmingSportId,
                    Code = "SWIM-JUNIOR",
                    NameEn = "Learn-to-Swim Program",
                    NameAr = "برنامج تعليم السباحة",
                    DescriptionEn =
                        "Foundational stroke technique, water safety, and endurance for juniors.",
                    DescriptionAr = "تقنيات السباحة والسلامة المائية والتحمل للأطفال.",
                    MinAge = 5,
                    MaxAge = 10,
                    Level = ProgramLevel.Beginner,
                    GenderCriteria = GenderCriteria.Mixed,
                    Status = ProgramStatus.Published,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
        await context.SaveChangesAsync(ct);

        // 7d. Offerings
        var offFootball = await context
            .Offerings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == OfferingFootballU10Id, ct);
        if (offFootball == null)
        {
            await context.Offerings.AddAsync(
                new ProgramOffering
                {
                    Id = OfferingFootballU10Id,
                    TenantId = UatTenantId,
                    ProgramId = FootballProgramId,
                    BranchId = BranchRiyadhId,
                    SeasonId = SeasonId,
                    ExternalLocationId = LocationSchoolPitchId,
                    NameEn = "Football U10 Term 1",
                    NameAr = "كرة القدم تحت 10 سنوات - الفصل الأول",
                    StartDate = new DateOnly(2026, 9, 1),
                    EndDate = new DateOnly(2026, 12, 31),
                    MinCapacity = 5,
                    MaxCapacity = 20,
                    EnrolledCount = 1,
                    Status = OfferingStatus.OpenForEnrollment,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        var offSwimming = await context
            .Offerings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == OfferingSwimmingJuniorsId, ct);
        if (offSwimming == null)
        {
            await context.Offerings.AddAsync(
                new ProgramOffering
                {
                    Id = OfferingSwimmingJuniorsId,
                    TenantId = UatTenantId,
                    ProgramId = SwimmingProgramId,
                    BranchId = BranchJeddahId,
                    SeasonId = SeasonId,
                    ExternalLocationId = LocationOlympicPoolId,
                    NameEn = "Swimming Juniors",
                    NameAr = "سباحة الصغار - الفصل الأول",
                    StartDate = new DateOnly(2026, 9, 1),
                    EndDate = new DateOnly(2026, 12, 31),
                    MinCapacity = 4,
                    MaxCapacity = 15,
                    EnrolledCount = 1,
                    Status = OfferingStatus.OpenForEnrollment,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
        await context.SaveChangesAsync(ct);

        // 7e. Athletes in Academy
        var athletes = new[]
        {
            new
            {
                MembershipNumber = "ATH-00001",
                ContactId = AthleteTariqContactId,
                ProfileId = AthleteProfileTariqId,
                GuardianId = (Guid?)GuardianFahadContactId,
                FirstEn = "Tariq",
                LastEn = "Al-Mansour",
                FirstAr = "طارق",
                LastAr = "المنصور",
                Dob = new DateOnly(2016, 4, 12),
                Gender = "Male",
                IsMinor = true,
                MedicalClearanceSigned = true,
                GuardianConsentSigned = true,
                GuardianName = (string?)"Fahad Al-Mansour",
                GuardianPhone = (string?)"+966500000001",
                GuardianRelationship = (string?)"Father",
                EmergencyName = "Fahad Al-Mansour",
                EmergencyPhone = "+966500000001",
                BranchId = (Guid?)BranchRiyadhId,
            },
            new
            {
                MembershipNumber = "ATH-00002",
                ContactId = AthleteSaraContactId,
                ProfileId = AthleteProfileSaraId,
                GuardianId = (Guid?)GuardianFahadContactId,
                FirstEn = "Sara",
                LastEn = "Al-Mansour",
                FirstAr = "سارة",
                LastAr = "المنصور",
                Dob = new DateOnly(2018, 8, 20),
                Gender = "Female",
                IsMinor = true,
                MedicalClearanceSigned = false,
                GuardianConsentSigned = true,
                GuardianName = (string?)"Fahad Al-Mansour",
                GuardianPhone = (string?)"+966500000001",
                GuardianRelationship = (string?)"Father",
                EmergencyName = "Fahad Al-Mansour",
                EmergencyPhone = "+966500000001",
                BranchId = (Guid?)BranchJeddahId,
            },
            new
            {
                MembershipNumber = "ATH-00003",
                ContactId = AthleteKhaledContactId,
                ProfileId = AthleteProfileKhaledId,
                GuardianId = (Guid?)null,
                FirstEn = "Khaled",
                LastEn = "Omar",
                FirstAr = "خالد",
                LastAr = "عمر",
                Dob = new DateOnly(1998, 2, 15),
                Gender = "Male",
                IsMinor = false,
                MedicalClearanceSigned = true,
                GuardianConsentSigned = false,
                GuardianName = (string?)null,
                GuardianPhone = (string?)null,
                GuardianRelationship = (string?)null,
                EmergencyName = "Omar Al-Ghamdi",
                EmergencyPhone = "+966500000003",
                BranchId = (Guid?)BranchRiyadhId,
            },
        };

        var academyAthletes = new Dictionary<Guid, AcademyAthlete>();
        foreach (var a in athletes)
        {
            var existing = await context
                .Athletes.IgnoreQueryFilters()
                .FirstOrDefaultAsync(ath => ath.ContactId == a.ContactId, ct);
            if (existing == null)
            {
                existing = new AcademyAthlete
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    ContactId = a.ContactId,
                    AthleteProfileId = a.ProfileId,
                    GuardianContactId = a.GuardianId,
                    PrimaryBranchId = a.BranchId,
                    MembershipNumber = a.MembershipNumber,
                    QrCodeToken = GenerateQrCodeToken(),
                    FirstNameEn = a.FirstEn,
                    LastNameEn = a.LastEn,
                    FirstNameAr = a.FirstAr,
                    LastNameAr = a.LastAr,
                    DateOfBirth = a.Dob,
                    Gender = a.Gender,
                    IsMinor = a.IsMinor,
                    MedicalClearanceSigned = a.MedicalClearanceSigned,
                    GuardianConsentSigned = a.GuardianConsentSigned,
                    GuardianName = a.GuardianName,
                    GuardianPhone = a.GuardianPhone,
                    GuardianRelationship = a.GuardianRelationship,
                    EmergencyContactName = a.EmergencyName,
                    EmergencyContactPhone = a.EmergencyPhone,
                    IntakeDate = new DateOnly(2026, 9, 1),
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow,
                };
                await context.Athletes.AddAsync(existing, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                // Safely reconcile existing athlete records in UAT without data reset
                if (string.IsNullOrWhiteSpace(existing.MembershipNumber))
                {
                    existing.MembershipNumber = a.MembershipNumber;
                }
                if (string.IsNullOrWhiteSpace(existing.QrCodeToken))
                {
                    existing.QrCodeToken = GenerateQrCodeToken();
                }
                existing.Gender = a.Gender;
                existing.IsMinor = a.IsMinor;
                existing.MedicalClearanceSigned = a.MedicalClearanceSigned;
                existing.GuardianConsentSigned = a.GuardianConsentSigned;
                existing.GuardianName = a.GuardianName;
                existing.GuardianPhone = a.GuardianPhone;
                existing.GuardianRelationship = a.GuardianRelationship;
                existing.EmergencyContactName = a.EmergencyName;
                existing.EmergencyContactPhone = a.EmergencyPhone;
                existing.PrimaryBranchId = a.BranchId;
                existing.Status = "Active";
                if (existing.IntakeDate == default)
                {
                    existing.IntakeDate = new DateOnly(2026, 9, 1);
                }
                await context.SaveChangesAsync(ct);
            }
            academyAthletes[a.ContactId] = existing;
        }

        var seqGen = scope.ServiceProvider.GetService<ISequenceGenerator>();
        if (seqGen != null)
        {
            await seqGen.EnsureFloorAsync(
                UatTenantId,
                AthleteNumberGenerator.SequenceKey,
                athletes.Length,
                SequenceResetPeriod.None,
                ct
            );
        }

        // 7f. Enrollments
        var enrTariq = await context
            .Enrollments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.Id == EnrollmentTariqId, ct);
        if (enrTariq == null)
        {
            enrTariq = new AcademyEnrollment
            {
                Id = EnrollmentTariqId,
                TenantId = UatTenantId,
                AthleteId = academyAthletes[AthleteTariqContactId].Id,
                OfferingId = OfferingFootballU10Id,
                PayerContactId = GuardianFahadContactId,
                EnrollmentDate = new DateOnly(2026, 9, 1),
                Status = EnrollmentStatus.Active,
                PriceAmount = 500m,
                PriceCurrency = "SAR",
                BillingStatus = BillingStatus.Invoiced,
                FinanceInvoiceReference = "INV-HILAL-2026-00001",
                InvoicedAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTime.UtcNow,
            };
            await context.Enrollments.AddAsync(enrTariq, ct);
        }

        var enrSara = await context
            .Enrollments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(e => e.Id == EnrollmentSaraId, ct);
        if (enrSara == null)
        {
            enrSara = new AcademyEnrollment
            {
                Id = EnrollmentSaraId,
                TenantId = UatTenantId,
                AthleteId = academyAthletes[AthleteSaraContactId].Id,
                OfferingId = OfferingSwimmingJuniorsId,
                PayerContactId = GuardianFahadContactId,
                EnrollmentDate = new DateOnly(2026, 9, 1),
                Status = EnrollmentStatus.Active,
                PriceAmount = 600m,
                PriceCurrency = "SAR",
                BillingStatus = BillingStatus.Waived,
                Notes =
                    "[COMMERCIAL-WAIVER]: Sibling multi-sport scholarship approved by Academy Director",
                CreatedAt = DateTime.UtcNow,
            };
            await context.Enrollments.AddAsync(enrSara, ct);
        }
        else
        {
            // Reconcile existing Sara enrollment: BillingStatus = Waived satisfies domain invariant for Active status
            enrSara.Status = EnrollmentStatus.Active;
            enrSara.BillingStatus = BillingStatus.Waived;
            enrSara.Notes =
                "[COMMERCIAL-WAIVER]: Sibling multi-sport scholarship approved by Academy Director";
        }
        await context.SaveChangesAsync(ct);

        // 7g. Training Groups
        // Group 1: Falcons (Offering 1)
        var groupFalcons = await context
            .TrainingGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == GroupFootballFalconsId, ct);
        if (groupFalcons == null)
        {
            groupFalcons = new TrainingGroup
            {
                Id = GroupFootballFalconsId,
                TenantId = UatTenantId,
                OfferingId = OfferingFootballU10Id,
                NameEn = "U10 Football Falcons",
                NameAr = "صقور كرة القدم تحت 10 سنوات",
                Code = "GRP-FALCONS",
                MinCapacity = 4,
                MaxCapacity = 12,
                ActiveMemberCount = 1,
                Status = TrainingGroupStatus.Active,
                ScheduleDescriptionEn = "Mon/Wed 4:00 PM - 5:30 PM",
                ScheduleDescriptionAr = "الإثنين والأربعاء 4:00 م - 5:30 م",
                CreatedAt = DateTime.UtcNow,
            };
            await context.TrainingGroups.AddAsync(groupFalcons, ct);
        }

        // Group 2: Eagles (Offering 1 - target for transfer tests)
        var groupEagles = await context
            .TrainingGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == GroupFootballEaglesId, ct);
        if (groupEagles == null)
        {
            groupEagles = new TrainingGroup
            {
                Id = GroupFootballEaglesId,
                TenantId = UatTenantId,
                OfferingId = OfferingFootballU10Id,
                NameEn = "U10 Football Eagles",
                NameAr = "نسور كرة القدم تحت 10 سنوات",
                Code = "GRP-EAGLES",
                MinCapacity = 4,
                MaxCapacity = 12,
                ActiveMemberCount = 0,
                Status = TrainingGroupStatus.Active,
                ScheduleDescriptionEn = "Tue/Thu 4:00 PM - 5:30 PM",
                ScheduleDescriptionAr = "الثلاثاء والخميس 4:00 م - 5:30 م",
                CreatedAt = DateTime.UtcNow,
            };
            await context.TrainingGroups.AddAsync(groupEagles, ct);
        }

        // Group 3: Dolphins (Offering 2)
        var groupDolphins = await context
            .TrainingGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == GroupSwimmingDolphinsId, ct);
        if (groupDolphins == null)
        {
            groupDolphins = new TrainingGroup
            {
                Id = GroupSwimmingDolphinsId,
                TenantId = UatTenantId,
                OfferingId = OfferingSwimmingJuniorsId,
                NameEn = "Juniors Swim Dolphins",
                NameAr = "دلافين السباحة للصغار",
                Code = "GRP-DOLPHINS",
                MinCapacity = 3,
                MaxCapacity = 10,
                ActiveMemberCount = 1,
                Status = TrainingGroupStatus.Active,
                ScheduleDescriptionEn = "Sun/Tue 5:00 PM - 6:00 PM",
                ScheduleDescriptionAr = "الأحد والثلاثاء 5:00 م - 6:00 م",
                CreatedAt = DateTime.UtcNow,
            };
            await context.TrainingGroups.AddAsync(groupDolphins, ct);
        }
        await context.SaveChangesAsync(ct);

        // 7h. Training Group Memberships
        if (
            !await context
                .GroupMemberships.IgnoreQueryFilters()
                .AnyAsync(
                    m =>
                        m.GroupId == GroupFootballFalconsId
                        && m.AthleteId == academyAthletes[AthleteTariqContactId].Id,
                    ct
                )
        )
        {
            await context.GroupMemberships.AddAsync(
                new GroupMembership
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    GroupId = GroupFootballFalconsId,
                    EnrollmentId = EnrollmentTariqId,
                    AthleteId = academyAthletes[AthleteTariqContactId].Id,
                    StartDate = new DateOnly(2026, 9, 1),
                    Status = GroupMembershipStatus.Active,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        if (
            !await context
                .GroupMemberships.IgnoreQueryFilters()
                .AnyAsync(
                    m =>
                        m.GroupId == GroupSwimmingDolphinsId
                        && m.AthleteId == academyAthletes[AthleteSaraContactId].Id,
                    ct
                )
        )
        {
            await context.GroupMemberships.AddAsync(
                new GroupMembership
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    GroupId = GroupSwimmingDolphinsId,
                    EnrollmentId = EnrollmentSaraId,
                    AthleteId = academyAthletes[AthleteSaraContactId].Id,
                    StartDate = new DateOnly(2026, 9, 1),
                    Status = GroupMembershipStatus.Active,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // 7i. Training Group Coaches
        if (
            !await context
                .GroupCoaches.IgnoreQueryFilters()
                .AnyAsync(
                    c => c.GroupId == GroupFootballFalconsId && c.StaffMemberId == HeadCoachStaffId,
                    ct
                )
        )
        {
            await context.GroupCoaches.AddAsync(
                new TrainingGroupCoach
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    GroupId = GroupFootballFalconsId,
                    StaffMemberId = HeadCoachStaffId,
                    Role = GroupCoachRole.HeadCoach,
                    AssignedDate = new DateOnly(2026, 9, 1),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        if (
            !await context
                .GroupCoaches.IgnoreQueryFilters()
                .AnyAsync(
                    c =>
                        c.GroupId == GroupSwimmingDolphinsId && c.StaffMemberId == SwimCoachStaffId,
                    ct
                )
        )
        {
            await context.GroupCoaches.AddAsync(
                new TrainingGroupCoach
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    GroupId = GroupSwimmingDolphinsId,
                    StaffMemberId = SwimCoachStaffId,
                    Role = GroupCoachRole.HeadCoach,
                    AssignedDate = new DateOnly(2026, 9, 1),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        // 7j. Trials
        if (
            !await context
                .Trials.IgnoreQueryFilters()
                .AnyAsync(t => t.TenantId == UatTenantId && !t.IsDeleted, ct)
        )
        {
            await context.Trials.AddAsync(
                new AcademyTrial
                {
                    Id = TrialKhaledFootballId,
                    TenantId = UatTenantId,
                    AthleteId = academyAthletes[AthleteKhaledContactId].Id,
                    OfferingId = OfferingFootballU10Id,
                    ScheduledDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    ScheduledTime = "17:00",
                    Status = TrialStatus.Scheduled,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "  [Academy] Offerings, groups, rosters, and coach assignments ready ✅"
        );
    }

    // ── 8. Finance (Receivable Invoices and Billing History) ──
    private static async Task ProvisionFinanceAsync(
        IServiceProvider sp,
        ILogger logger,
        CancellationToken ct
    )
    {
        using var scope = sp.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();

        try
        {
            await MigratorDbContextFactory.EnsureSchemaAndMigrateAsync(
                scope.ServiceProvider,
                context,
                ct
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MigrateAsync Finance");
        }

        var existingInvoice = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                i => i.TenantId == UatTenantId && i.InvoiceNumber == "INV-HILAL-2026-00001",
                ct
            );

        if (existingInvoice == null)
        {
            await context.CustomerInvoices.AddAsync(
                new CustomerInvoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = UatTenantId,
                    InvoiceNumber = "INV-HILAL-2026-00001",
                    Status = Finance.Domain.Entities.InvoiceStatus.Issued,
                    CustomerContactId = AthleteTariqContactId,
                    PayerContactId = GuardianFahadContactId,
                    CurrencyCode = "SAR",
                    SubtotalAmount = 500m,
                    TotalAmount = 500m,
                    PaidAmount = 0m,
                    IssuedAtUtc = DateTime.UtcNow.AddDays(-5),
                    DueAtUtc = DateTime.UtcNow.AddDays(25),
                    Source = "AcademyEnrollment",
                    SourceReference = $"academy-enrollment:{EnrollmentTariqId:N}",
                    CreatedAt = DateTime.UtcNow.AddDays(-5),
                },
                ct
            );

            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "  [Finance] Real Finance-owned invoice created for Tariq's enrollment ✅"
            );
        }
    }

    private static string GenerateQrCodeToken() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
}
