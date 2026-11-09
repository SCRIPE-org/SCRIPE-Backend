using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Smart role and admin seeder — self-healing on every startup.
/// • Ensures SYSTEM_SUPER_ADMIN role exists (re-creates if deleted)
/// • Ensures SYSTEM_DEFAULT role exists (re-creates if deleted)
/// • Ensures 'superadmin' user exists (re-creates if deleted)
/// • Ensures super admin role has ALL permissions assigned
///
/// Uses ChangeTracker.Clear() between phases to avoid Oracle EF Core concurrency
/// issues with ValueGeneratedOnAdd GUIDs.
/// </summary>
public static class RoleAndAdminSeeder
{
    public static async Task SyncAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct,
        IEnumerable<Core.Application.Abstractions.Seeding.IModulePermissionProvider>? permissionProviders =
            null,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        // ═══════════════════════════════════════════════════
        //  1. Ensure SYSTEM_SUPER_ADMIN role
        // ═══════════════════════════════════════════════════
        var superAdminRoleId = await EnsureSuperAdminRoleAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2. Sync permissions on SYSTEM_SUPER_ADMIN role
        // ═══════════════════════════════════════════════════
        await SyncRolePermissionsAsync(context, superAdminRoleId, allPermissions, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2b. Sync tenant permissions & tenant super admin roles
        // ═══════════════════════════════════════════════════
        await SyncTenantSuperAdminRolesAsync(context, allPermissions, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2c. Ensure auto subdomains for all tenants (self-healing)
        // ═══════════════════════════════════════════════════
        await EnsureTenantDomainsAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  3. Ensure SYSTEM_DEFAULT role
        // ═══════════════════════════════════════════════════
        await EnsureDefaultRoleAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  3b. Sync default role grants declared on PermissionDefinitions
        // ═══════════════════════════════════════════════════
        if (permissionProviders is not null)
        {
            await SyncDefaultRoleGrantsAsync(
                context,
                allPermissions,
                permissionProviders,
                logger,
                ct
            );
        }

        // ═══════════════════════════════════════════════════
        //  4. Ensure 'superadmin' user + role assignment
        // ═══════════════════════════════════════════════════
        await EnsureSuperAdminUserAsync(
            context,
            passwordHasher,
            superAdminRoleId,
            logger,
            ct,
            configuration,
            hostEnvironment
        );

        logger.LogDebug("Role and admin sync complete");
    }

    private static async Task<Guid> EnsureSuperAdminRoleAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var role = await context
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);

        if (role != null)
            return role.Id;

        logger.LogWarning("SYSTEM_SUPER_ADMIN role missing — recreating...");

        var newRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "System Super Admin",
            NameAr = "مدير النظام الأعلى",
            Code = "SYSTEM_SUPER_ADMIN",
            DescriptionEn = "Full system access - highest privilege",
            DescriptionAr = "وصول كامل للنظام - الصلاحية الأعلى",
            IsSystem = true,
            IsDeletable = false,
            IsPermissionLocked = false,
            IsActive = true,
            Priority = 0,
            TenantId = null,
            CreatedAt = DateTime.UtcNow,
        };
        await context.Roles.AddAsync(newRole, ct);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        logger.LogInformation("SYSTEM_SUPER_ADMIN role recreated (Id={Id})", newRole.Id);
        return newRole.Id;
    }

    private static async Task SyncRolePermissionsAsync(
        IdentityDbContext context,
        Guid roleId,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        var isInMemory =
            context.Database.ProviderName?.EndsWith("InMemory", StringComparison.OrdinalIgnoreCase)
            == true;

        // Check if role is locked — temporarily unlock if needed
        var isLocked = await context
            .Roles.Where(r => r.Id == roleId)
            .Select(r => r.IsPermissionLocked)
            .FirstAsync(ct);

        if (isLocked)
        {
            if (isInMemory)
            {
                var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct);
                if (role != null)
                {
                    role.IsPermissionLocked = false;
                    await context.SaveChangesAsync(ct);
                }
            }
            else
            {
                await context
                    .Roles.Where(r => r.Id == roleId)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, false), ct);
            }
        }

        // Get existing permission IDs for this role
        var existingPermIds = await context
            .Set<RolePermission>()
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.PermissionId)
            .ToHashSetAsync(ct);

        // Build list of new assignments
        var newAssignments = new List<RolePermission>();
        foreach (var perm in allPermissions)
        {
            if (!existingPermIds.Contains(perm.Id))
            {
                newAssignments.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = roleId,
                        PermissionId = perm.Id,
                        RestrictedFieldsJson = "[]",
                        ScopeOverride = "all_tenants",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
            }
        }

        if (newAssignments.Count > 0)
        {
            await context.Set<RolePermission>().AddRangeAsync(newAssignments, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation(
                "Assigned {Count} new permission(s) to SYSTEM_SUPER_ADMIN role",
                newAssignments.Count
            );
        }

        // Re-lock the role
        if (isInMemory)
        {
            var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct);
            if (role != null)
            {
                role.IsPermissionLocked = true;
                await context.SaveChangesAsync(ct);
            }
        }
        else
        {
            await context
                .Roles.Where(r => r.Id == roleId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, true), ct);
        }
    }

    private static async Task SyncTenantSuperAdminRolesAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantSuperAdminRoles = await context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsTenantSuperAdmin && r.TenantId != null && !r.IsDeleted)
            .ToListAsync(ct);

        if (tenantSuperAdminRoles.Count == 0)
            return;

        var nonPlatformPermissions = allPermissions.Where(p => !p.PlatformOnly).ToList();

        foreach (var role in tenantSuperAdminRoles)
        {
            var tenantId = role.TenantId!.Value;

            // 1. Ensure tenant has permissions in TenantPermission pool
            var existingTenantPermIds = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.TenantId == tenantId && !tp.IsDeleted)
                .Select(tp => tp.PermissionId)
                .ToHashSetAsync(ct);

            var newTenantPerms = new List<TenantPermission>();
            foreach (var perm in nonPlatformPermissions)
            {
                if (!existingTenantPermIds.Contains(perm.Id))
                {
                    newTenantPerms.Add(
                        new TenantPermission
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PermissionId = perm.Id,
                            AssignedBy = role.Id,
                            AssignedAt = DateTime.UtcNow,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }

            if (newTenantPerms.Count > 0)
            {
                await context.Set<TenantPermission>().AddRangeAsync(newTenantPerms, ct);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
            }

            var isInMemory =
                context.Database.ProviderName?.EndsWith(
                    "InMemory",
                    StringComparison.OrdinalIgnoreCase
                ) == true;
            var isLocked = role.IsPermissionLocked;
            if (isLocked)
            {
                if (isInMemory)
                {
                    role.IsPermissionLocked = false;
                    await context.SaveChangesAsync(ct);
                }
                else
                {
                    await context
                        .Roles.IgnoreQueryFilters()
                        .Where(r => r.Id == role.Id)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(r => r.IsPermissionLocked, false),
                            ct
                        );
                }
            }

            var existingRolePermIds = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id && !rp.IsDeleted)
                .Select(rp => rp.PermissionId)
                .ToHashSetAsync(ct);

            var newRolePerms = new List<RolePermission>();
            foreach (var perm in nonPlatformPermissions)
            {
                if (!existingRolePermIds.Contains(perm.Id))
                {
                    newRolePerms.Add(
                        new RolePermission
                        {
                            Id = Guid.NewGuid(),
                            RoleId = role.Id,
                            PermissionId = perm.Id,
                            ScopeOverride = "hierarchy",
                            RestrictedFieldsJson = "[]",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }

            if (newRolePerms.Count > 0)
            {
                await context.Set<RolePermission>().AddRangeAsync(newRolePerms, ct);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();

                logger.LogInformation(
                    "Synced {Count} new permission(s) to Tenant Super Admin role '{RoleCode}' for Tenant {TenantId}",
                    newRolePerms.Count,
                    role.Code,
                    tenantId
                );
            }

            if (isLocked)
            {
                if (isInMemory)
                {
                    role.IsPermissionLocked = true;
                    await context.SaveChangesAsync(ct);
                }
                else
                {
                    await context
                        .Roles.IgnoreQueryFilters()
                        .Where(r => r.Id == role.Id)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(r => r.IsPermissionLocked, true),
                            ct
                        );
                }
            }
        }
    }

    private static async Task EnsureDefaultRoleAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var exists = await context
            .Roles.AsNoTracking()
            .AnyAsync(r => r.Code == "SYSTEM_DEFAULT", ct);

        if (exists)
            return;

        logger.LogWarning("SYSTEM_DEFAULT role missing — recreating...");

        var defaultRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "System Default",
            NameAr = "الافتراضي للنظام",
            Code = "SYSTEM_DEFAULT",
            DescriptionEn = "Default system role with no permissions",
            DescriptionAr = "الصلاحية الافتراضية للنظام",
            IsSystem = true,
            IsDeletable = false,
            IsDefaultRole = true,
            IsActive = true,
            Priority = 999,
            TenantId = null,
            CreatedAt = DateTime.UtcNow,
        };
        await context.Roles.AddAsync(defaultRole, ct);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        logger.LogInformation("SYSTEM_DEFAULT role recreated (Id={Id})", defaultRole.Id);
    }

    private static async Task EnsureSuperAdminUserAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        Guid superAdminRoleId,
        ILogger logger,
        CancellationToken ct,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        var admin = await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId
                    || a.Username == "superadmin"
                    || a.Email == "admin-seif@scripe.org",
                ct
            );

        Guid adminId;

        if (admin == null)
        {
            logger.LogWarning("Super admin user 'superadmin' missing — recreating...");

            var initialPassword =
                Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD")
                ?? configuration?["SCRIPE_SUPERADMIN_INITIAL_PASSWORD"]
                ?? configuration?["SeedDatabase:SuperAdminInitialPassword"];

            if (string.IsNullOrWhiteSpace(initialPassword))
            {
                var isProduction =
                    (hostEnvironment?.IsProduction() == true)
                    || string.Equals(
                        Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
                        "Production",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || string.Equals(
                        configuration?["ASPNETCORE_ENVIRONMENT"],
                        "Production",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || string.Equals(
                        Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"),
                        "Production",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || string.Equals(
                        configuration?["DOTNET_ENVIRONMENT"],
                        "Production",
                        StringComparison.OrdinalIgnoreCase
                    );

                if (isProduction)
                {
                    throw new InvalidOperationException(
                        "Initial SuperAdmin credentials must be configured via environment variable 'SCRIPE_SUPERADMIN_INITIAL_PASSWORD' or 'SeedDatabase:SuperAdminInitialPassword' when seeding a fresh production environment."
                    );
                }

                initialPassword = "P@ssw0rd";
            }

            var newAdmin = new Admin
            {
                Id = Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId,
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash(initialPassword),
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                Email = "admin-seif@scripe.org",
                PhoneNumber = "+201555186702",
                IsAccountActivated = true,
            };
            await context.Admins.AddAsync(newAdmin, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            adminId = newAdmin.Id;
            logger.LogInformation("Super admin user recreated (Id={Id})", adminId);
        }
        else
        {
            adminId = admin.Id;
        }

        // Ensure admin has the SYSTEM_SUPER_ADMIN role
        var hasRole = await context
            .Set<AdminRole>()
            .AsNoTracking()
            .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == superAdminRoleId, ct);

        if (!hasRole)
        {
            logger.LogWarning("Super admin missing SYSTEM_SUPER_ADMIN role assignment — fixing...");

            await context
                .Set<AdminRole>()
                .AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        RoleId = superAdminRoleId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation("Role assignment fixed for super admin");
        }
    }

    private static async Task SyncDefaultRoleGrantsAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        IEnumerable<Core.Application.Abstractions.Seeding.IModulePermissionProvider> permissionProviders,
        ILogger logger,
        CancellationToken ct
    )
    {
        var definitionsWithRoles = permissionProviders
            .SelectMany(p => p.GetPermissions())
            .Where(d => d.DefaultRoles is { Count: > 0 })
            .ToList();

        if (definitionsWithRoles.Count == 0)
            return;

        var permissionByKey = allPermissions.ToDictionary(
            p => $"{p.Resource}.{p.Action}",
            StringComparer.OrdinalIgnoreCase
        );

        var roles = await context
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .ToListAsync(ct);

        var newAssignments = new List<RolePermission>();

        foreach (var def in definitionsWithRoles)
        {
            var key = $"{def.Resource}.{def.Action}";
            if (!permissionByKey.TryGetValue(key, out var permission))
                continue;

            var targetRoleNames = new HashSet<string>(
                def.DefaultRoles!,
                StringComparer.OrdinalIgnoreCase
            );

            var matchingRoles = roles
                .Where(r => targetRoleNames.Contains(r.Code) || targetRoleNames.Contains(r.NameEn))
                .ToList();

            foreach (var role in matchingRoles)
            {
                var exists = await context
                    .Set<RolePermission>()
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(
                        rp =>
                            rp.RoleId == role.Id
                            && rp.PermissionId == permission.Id
                            && !rp.IsDeleted,
                        ct
                    );

                if (!exists)
                {
                    newAssignments.Add(
                        new RolePermission
                        {
                            Id = Guid.NewGuid(),
                            RoleId = role.Id,
                            PermissionId = permission.Id,
                            RestrictedFieldsJson = "[]",
                            ScopeOverride = "own_tenant",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }
        }

        if (newAssignments.Count > 0)
        {
            await context.Set<RolePermission>().AddRangeAsync(newAssignments, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation(
                "Assigned {Count} default role permission grant(s) from module permission providers",
                newAssignments.Count
            );
        }
    }

    private static async Task EnsureTenantDomainsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenants = await context
            .Tenants.IgnoreQueryFilters()
            .Where(t => !t.IsDeleted && t.IsActive)
            .ToListAsync(ct);

        if (tenants.Count == 0)
            return;

        var addedCount = 0;
        foreach (var tenant in tenants)
        {
            var sub = tenant.Code.Trim().ToLowerInvariant();
            var primaryDomain = $"{sub}.admin.scripe.org";

            // Remove any other auto-generated or stray domains for this tenant
            var extraneousDomains = await context
                .TenantDomains.IgnoreQueryFilters()
                .Where(td => td.TenantId == tenant.Id && td.Domain != primaryDomain)
                .ToListAsync(ct);

            if (extraneousDomains.Count > 0)
            {
                context.TenantDomains.RemoveRange(extraneousDomains);
                logger.LogInformation(
                    "Cleaned {Count} non-standard domain(s) for tenant {Code}",
                    extraneousDomains.Count,
                    tenant.Code
                );
            }

            var existingAutoDomain = await context
                .TenantDomains.IgnoreQueryFilters()
                .FirstOrDefaultAsync(td => td.Domain == primaryDomain, ct);

            if (existingAutoDomain == null)
            {
                var autoDomain = new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    Domain = primaryDomain,
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerifiedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.TenantDomains.AddAsync(autoDomain, ct);
                addedCount++;
            }
            else
            {
                existingAutoDomain.IsPrimary = true;
                existingAutoDomain.IsVerified = true;
                existingAutoDomain.IsDeleted = false;
                existingAutoDomain.DeletedAt = null;
            }
        }

        if (addedCount > 0)
        {
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
            logger.LogInformation(
                "Self-healed {Count} missing tenant auto subdomain(s)",
                addedCount
            );
        }
    }
}
