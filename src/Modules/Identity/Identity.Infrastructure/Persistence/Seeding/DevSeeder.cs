// FILE-EXCEPTION: file length
using Bogus;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only seeder that simulates a mature, 10-year-old enterprise system.
/// Creates ~2,000 tenants, ~200,000 admins, ~60,000 roles, ~600,000+ role-assignments,
/// audit logs, notifications, webhook subscriptions, and realistic churn.
///
/// Runs only once: skips if the Tenants table already has data (beyond the
/// system-seeded rows).
/// </summary>
public static class DevSeeder
{
    // ═══════════════════════════════════════════════════════════════
    //  CONFIGURABLE CONSTANTS
    // ═══════════════════════════════════════════════════════════════
    private const int RootTenantCount = 2;
    private const int AvgChildrenPerRoot = 2;
    private const int AdminsPerTenant = 2;
    private const int RolesPerTenant = 3;
    private const int SystemSuperAdminCount = 2;
    private const int SystemRoleCount = 2;
    private const int AuditLogCount = 2;
    private const int NotificationsPerAdmin = 2;
    private const int BatchSize = 2;
    private const int HistoryYears = 2;

    // Churn rates
    private const double TenantDeleteRate = 0.05;
    private const double TenantInactiveRate = 0.05;
    private const double AdminDeleteRate = 0.10;
    private const double AdminInactiveRate = 0.05;
    private const double RoleDeleteRate = 0.08;

    // Role templates for realistic company roles
    private static readonly string[][] RoleTemplates =
    [
        ["CEO", "المدير التنفيذي"],
        ["CTO", "المدير التقني"],
        ["CFO", "المدير المالي"],
        ["HR Manager", "مدير الموارد البشرية"],
        ["IT Administrator", "مدير تقنية المعلومات"],
        ["Sales Manager", "مدير المبيعات"],
        ["Marketing Lead", "مدير التسويق"],
        ["Accountant", "محاسب"],
        ["Projects Coordinator", "منسق المشاريع"],
        ["Customer Support", "دعم العملاء"],
        ["Operations Manager", "مدير العمليات"],
        ["Quality Assurance", "ضمان الجودة"],
        ["Team Lead", "قائد الفريق"],
        ["Senior Developer", "مطور أول"],
        ["Junior Developer", "مطور مبتدئ"],
        ["Intern", "متدرب"],
        ["Data Analyst", "محلل بيانات"],
        ["Security Officer", "مسؤول أمن"],
        ["Compliance Officer", "مسؤول امتثال"],
        ["Procurement Specialist", "أخصائي مشتريات"],
    ];

    private static readonly string[] ThemeColors =
    [
        "#3B82F6",
        "#10B981",
        "#F59E0B",
        "#EF4444",
        "#8B5CF6",
        "#EC4899",
        "#06B6D4",
        "#84CC16",
    ];

    private static readonly string[] WebhookEvents =
    [
        "admin.created",
        "admin.updated",
        "admin.deleted",
        "tenant.created",
        "tenant.updated",
        "role.created",
        "role.updated",
        "permission.changed",
    ];

    // ═══════════════════════════════════════════════════════════════
    //  ENTRY POINT
    // ═══════════════════════════════════════════════════════════════

    public static async Task SeedAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Guard: skip if dev data already exists
        var tenantCount = await context.Tenants.CountAsync(ct);
        if (tenantCount > 0)
        {
            logger.LogInformation(
                "Dev seeder: tenants already exist ({Count}), skipping",
                tenantCount
            );
            return;
        }

        logger.LogInformation("══════════════════════════════════════════");
        logger.LogInformation("  DEV SEEDER — Simulating 1-year enterprise");
        logger.LogInformation("══════════════════════════════════════════");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var originalAutoDetect = context.ChangeTracker.AutoDetectChangesEnabled;
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            var faker = new Faker();
            var hashedPassword = passwordHasher.Hash("P@ssw0rd");

            // 1. System Super Admins
            var systemAdmins = await SeedSystemAdminsAsync(
                context,
                hashedPassword,
                faker,
                logger,
                ct
            );

            // 2. System Roles
            var systemRoles = await SeedSystemRolesAsync(
                context,
                allPermissions,
                faker,
                logger,
                ct
            );

            // 3. Tenant Hierarchy
            var tenants = await SeedTenantHierarchyAsync(
                context,
                allPermissions,
                faker,
                logger,
                ct
            );

            // 4. Populate Tenants (Roles + Admins + Assignments)
            await SeedTenantContentAsync(
                context,
                tenants,
                allPermissions,
                hashedPassword,
                faker,
                logger,
                ct
            );

            // 5. Audit Logs
            await SeedAuditLogsAsync(context, systemAdmins, tenants, faker, logger, ct);

            // 6. Notifications
            await SeedNotificationsAsync(context, tenants, faker, logger, ct);

            // 7. Webhook Subscriptions (for larger tenants)
            await SeedWebhooksAsync(context, tenants, faker, logger, ct);

            sw.Stop();
            logger.LogInformation("══════════════════════════════════════════");
            logger.LogInformation("  DEV SEEDER COMPLETE — {Elapsed:F1}s", sw.Elapsed.TotalSeconds);
            logger.LogInformation("══════════════════════════════════════════");
        }
        finally
        {
            context.ChangeTracker.AutoDetectChangesEnabled = originalAutoDetect;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  1. SYSTEM SUPER ADMINS
    // ═══════════════════════════════════════════════════════════════

    private static async Task<List<Admin>> SeedSystemAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation(
            "[1/7] Seeding {Count} system super admins...",
            SystemSuperAdminCount
        );

        var admins = new List<Admin>(SystemSuperAdminCount);
        for (var i = 0; i < SystemSuperAdminCount; i++)
        {
            var createdAt = faker.Date.Between(
                DateTime.UtcNow.AddYears(-HistoryYears),
                DateTime.UtcNow.AddYears(-2)
            );
            admins.Add(
                new Admin
                {
                    Id = Guid.NewGuid(),
                    Username = $"sysadmin{i + 1:D3}",
                    Email = $"sysadmin{i + 1:D3}@scripe-dev.local",
                    FirstName = faker.Name.FirstName(),
                    LastName = faker.Name.LastName(),
                    PhoneNumber = faker.Phone.PhoneNumber("+2##########"),
                    PasswordHash = hashedPassword,
                    TenantId = null,
                    IsSuperAdmin = true,
                    IsProtected = i < 3,
                    IsActive = faker.Random.Float() > AdminInactiveRate,
                    IsDeleted = faker.Random.Float() < AdminDeleteRate && i > 5,
                    DeletedAt =
                        faker.Random.Float() < AdminDeleteRate && i > 5
                            ? faker.Date.Between(createdAt.AddMonths(6), DateTime.UtcNow)
                            : null,
                    IsTwoFactorEnabled = faker.Random.Bool(0.3f),
                    FailedLoginAttempts = faker.Random.Int(0, 3),
                    LastLoginAt = faker.Date.Recent(30),
                    PasswordLastChanged = faker.Date.Recent(90),
                    CreatedAt = createdAt,
                }
            );
        }

        await context.Admins.AddRangeAsync(admins, ct);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        // Assign SYSTEM_SUPER_ADMIN role to all system admins
        var superAdminRole = await context
            .Roles.AsNoTracking()
            .FirstAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);

        var adminRoles = admins
            .Where(a => !a.IsDeleted)
            .Select(a => new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = a.Id,
                RoleId = superAdminRole.Id,
                TenantId = null,
                InheritToChildren = true,
                IsActive = true,
                CreatedAt = a.CreatedAt,
            })
            .ToList();

        await BatchInsertAsync(context, adminRoles, logger, "system admin roles", ct);

        logger.LogInformation("[1/7] ✓ System admins seeded");
        return admins;
    }

    // ═══════════════════════════════════════════════════════════════
    //  2. SYSTEM ROLES
    // ═══════════════════════════════════════════════════════════════

    private static async Task<List<Role>> SeedSystemRolesAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation("[2/7] Seeding {Count} system roles...", SystemRoleCount);

        var roles = new List<Role>(SystemRoleCount);
        var usedCodes = new HashSet<string>();

        for (var i = 0; i < SystemRoleCount; i++)
        {
            var code = GenerateUniqueCode(faker, usedCodes, "SYS");
            var createdAt = faker.Date.Between(
                DateTime.UtcNow.AddYears(-HistoryYears),
                DateTime.UtcNow
            );
            var isDeleted = faker.Random.Float() < RoleDeleteRate;

            roles.Add(
                new Role
                {
                    Id = Guid.NewGuid(),
                    NameEn = $"System Role {code}",
                    NameAr = $"دور النظام {code}",
                    Code = code,
                    DescriptionEn = faker.Lorem.Sentence(8),
                    DescriptionAr = faker.Lorem.Sentence(6),
                    TenantId = null,
                    IsSystem = true,
                    IsDeletable = true,
                    IsPermissionLocked = false,
                    IsActive = !isDeleted && faker.Random.Float() > 0.05,
                    IsDeleted = isDeleted,
                    DeletedAt = isDeleted
                        ? faker.Date.Between(createdAt.AddMonths(1), DateTime.UtcNow)
                        : null,
                    Priority = faker.Random.Int(10, 900),
                    CreatedAt = createdAt,
                }
            );
        }

        await BatchInsertAsync(context, roles, logger, "system roles", ct);

        // Assign random permissions to each role
        var rolePerms = new List<RolePermission>();
        foreach (var role in roles.Where(r => !r.IsDeleted))
        {
            var permCount = faker.Random.Int(3, Math.Min(allPermissions.Count, 30));
            var selectedPerms = faker.PickRandom(allPermissions, permCount).ToList();

            foreach (var perm in selectedPerms)
            {
                rolePerms.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = role.Id,
                        PermissionId = perm.Id,
                        ScopeOverride = faker.PickRandom(
                            "own_tenant",
                            "all_tenants",
                            "own_and_children"
                        ),
                        RestrictedFieldsJson = "[]",
                        IsActive = true,
                        CreatedAt = role.CreatedAt,
                    }
                );
            }
        }

        await BatchInsertAsync(context, rolePerms, logger, "system role permissions", ct);

        logger.LogInformation(
            "[2/7] ✓ System roles seeded ({Roles} roles, {Perms} assignments)",
            roles.Count,
            rolePerms.Count
        );
        return roles;
    }

    // ═══════════════════════════════════════════════════════════════
    //  3. TENANT HIERARCHY
    // ═══════════════════════════════════════════════════════════════

    private static async Task<List<Tenant>> SeedTenantHierarchyAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation(
            "[3/7] Seeding tenant hierarchy ({Roots} roots × ~{Children} children)...",
            RootTenantCount,
            AvgChildrenPerRoot
        );

        var allTenants = new List<Tenant>(RootTenantCount * (AvgChildrenPerRoot + 1));
        var tenantSettings = new List<TenantSettings>();
        var tenantPermissions = new List<TenantPermission>();
        var usedCodes = new HashSet<string>();

        for (var r = 0; r < RootTenantCount; r++)
        {
            var rootCreatedAt = faker.Date.Between(
                DateTime.UtcNow.AddYears(-HistoryYears),
                DateTime.UtcNow.AddYears(-1)
            );
            var rootCode = GenerateUniqueCode(faker, usedCodes, "HQ");
            var isDeleted = faker.Random.Float() < TenantDeleteRate;

            var root = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = faker.Company.CompanyName(),
                Code = rootCode,
                ParentTenantId = null,
                HierarchyLevel = 0,
                HierarchyPath = "/",
                Description = faker.Company.CatchPhrase(),
                Address = faker.Address.FullAddress(),
                IsActive = !isDeleted && faker.Random.Float() > TenantInactiveRate,
                IsDeleted = isDeleted,
                DeletedAt = isDeleted
                    ? faker.Date.Between(rootCreatedAt.AddMonths(6), DateTime.UtcNow)
                    : null,
                CreatedAt = rootCreatedAt,
            };
            root.HierarchyPath = $"/{root.Id}/";
            allTenants.Add(root);

            // Settings
            tenantSettings.Add(CreateTenantSettings(root.Id, faker, rootCreatedAt));

            // Permissions — grant all to root tenants
            foreach (var perm in allPermissions)
            {
                tenantPermissions.Add(
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = root.Id,
                        PermissionId = perm.Id,
                        AssignedBy = Guid.Empty,
                        AssignedAt = rootCreatedAt,
                        IsActive = true,
                        CreatedAt = rootCreatedAt,
                    }
                );
            }

            // Build children with mixed hierarchy depth
            var descendants = new List<Tenant> { root };
            var childCount = faker.Random.Int(AvgChildrenPerRoot - 10, AvgChildrenPerRoot + 10);

            for (var c = 0; c < childCount; c++)
            {
                // Pick a random parent from existing descendants
                // Bias towards shallower parents for realistic tree shape
                var parentIdx = faker.Random.Int(
                    0,
                    Math.Min(descendants.Count - 1, descendants.Count / 2 + 1)
                );
                var parent = descendants[parentIdx];

                var childCreatedAt = faker.Date.Between(
                    parent.CreatedAt.AddDays(30),
                    DateTime.UtcNow
                );
                var childCode = GenerateUniqueCode(faker, usedCodes, "BR");
                var childDeleted = faker.Random.Float() < TenantDeleteRate;

                var child = new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = faker.Company.CompanyName(),
                    Code = childCode,
                    ParentTenantId = parent.Id,
                    HierarchyLevel = parent.HierarchyLevel + 1,
                    HierarchyPath = $"{parent.HierarchyPath}{Guid.NewGuid()}/", // Temp — fix below
                    Description = faker.Company.CatchPhrase(),
                    Address = faker.Address.FullAddress(),
                    IsActive = !childDeleted && faker.Random.Float() > TenantInactiveRate,
                    IsDeleted = childDeleted,
                    DeletedAt = childDeleted
                        ? faker.Date.Between(childCreatedAt.AddMonths(1), DateTime.UtcNow)
                        : null,
                    CreatedAt = childCreatedAt,
                };
                child.HierarchyPath = $"{parent.HierarchyPath}{child.Id}/";
                allTenants.Add(child);
                descendants.Add(child);

                tenantSettings.Add(CreateTenantSettings(child.Id, faker, childCreatedAt));

                // Inherit subset of parent permissions
                var inheritCount = faker.Random.Int(
                    (int)(allPermissions.Count * 0.5),
                    allPermissions.Count
                );
                var inheritedPerms = faker.PickRandom(allPermissions, inheritCount);
                foreach (var perm in inheritedPerms)
                {
                    tenantPermissions.Add(
                        new TenantPermission
                        {
                            Id = Guid.NewGuid(),
                            TenantId = child.Id,
                            PermissionId = perm.Id,
                            AssignedBy = Guid.Empty,
                            AssignedAt = childCreatedAt,
                            IsActive = true,
                            CreatedAt = childCreatedAt,
                        }
                    );
                }
            }
        }

        logger.LogInformation("  Inserting {Count} tenants...", allTenants.Count);
        await BatchInsertAsync(context, allTenants, logger, "tenants", ct);
        await BatchInsertAsync(context, tenantSettings, logger, "tenant settings", ct);
        await BatchInsertAsync(context, tenantPermissions, logger, "tenant permissions", ct);

        logger.LogInformation(
            "[3/7] ✓ Hierarchy seeded ({Tenants} tenants, max depth {Depth})",
            allTenants.Count,
            allTenants.Max(t => t.HierarchyLevel)
        );
        return allTenants;
    }

    // ═══════════════════════════════════════════════════════════════
    //  4. POPULATE TENANT CONTENT (Roles + Admins + Assignments)
    // ═══════════════════════════════════════════════════════════════

    private static async Task SeedTenantContentAsync(
        IdentityDbContext context,
        List<Tenant> tenants,
        List<Permission> allPermissions,
        string hashedPassword,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation(
            "[4/7] Populating tenant content ({Tenants} tenants × {Admins} admins × {Roles} roles)...",
            tenants.Count,
            AdminsPerTenant,
            RolesPerTenant
        );

        var activeTenants = tenants.Where(t => !t.IsDeleted).ToList();
        var totalAdmins = 0;
        var totalRoles = 0;
        var totalAdminRoles = 0;
        var totalRolePerms = 0;
        var totalRoleMenuItems = 0;

        // Get existing menu items for RoleMenuItem seeding
        var menuItems = await context.MenuItems.AsNoTracking().Select(m => m.Id).ToListAsync(ct);

        // Process tenants in chunks to manage memory
        var tenantChunks = activeTenants.Chunk(50).ToList();

        for (var chunkIdx = 0; chunkIdx < tenantChunks.Count; chunkIdx++)
        {
            var chunk = tenantChunks[chunkIdx];
            var chunkRoles = new List<Role>();
            var chunkAdmins = new List<Admin>();
            var chunkAdminRoles = new List<AdminRole>();
            var chunkRolePerms = new List<RolePermission>();
            var chunkRoleMenuItems = new List<RoleMenuItem>();
            var usedCodes = new HashSet<string>();

            foreach (var tenant in chunk)
            {
                // ─── Create Roles ───
                var tenantRoles = new List<Role>();

                // Super Admin role for tenant
                // Note: IsPermissionLocked MUST be false during seeding to assign permissions.
                // In a real app, this might be locked, but for seeding we need to grant the permissions.
                var superCode = GenerateUniqueCode(faker, usedCodes, $"T{tenant.Code}_SA");
                var tenantSuperRole = new Role
                {
                    Id = Guid.NewGuid(),
                    NameEn = $"Super Admin - {tenant.Name}",
                    NameAr = $"المدير الأعلى - {tenant.Name}",
                    Code = superCode,
                    DescriptionEn = "Full access within this tenant (Protected)",
                    DescriptionAr = "وصول كامل داخل هذا المستأجر (محمي)",
                    TenantId = tenant.Id,
                    IsSystem = false,
                    IsTenantSuperAdmin = true,
                    IsDeletable = false, // PROTECTED ROLE
                    IsPermissionLocked = false, // Must be unlocked to seed permissions initially
                    IsActive = true,
                    Priority = 0,
                    CreatedAt = tenant.CreatedAt,
                };
                tenantRoles.Add(tenantSuperRole);

                // Default role for tenant
                var defaultCode = GenerateUniqueCode(faker, usedCodes, $"T{tenant.Code}_DF");
                tenantRoles.Add(
                    new Role
                    {
                        Id = Guid.NewGuid(),
                        NameEn = $"Default - {tenant.Name}",
                        NameAr = $"الافتراضي - {tenant.Name}",
                        Code = defaultCode,
                        DescriptionEn = "Default role with basic access",
                        DescriptionAr = "الدور الافتراضي مع وصول أساسي",
                        TenantId = tenant.Id,
                        IsSystem = false,
                        IsDefaultRole = true,
                        IsDeletable = false,
                        IsActive = true,
                        Priority = 999,
                        CreatedAt = tenant.CreatedAt,
                    }
                );

                // Named roles from templates
                var templateCount = Math.Min(RoleTemplates.Length, RolesPerTenant - 2);
                var selectedTemplates = faker.PickRandom(RoleTemplates, templateCount).ToList();
                foreach (var template in selectedTemplates)
                {
                    var roleCode = GenerateUniqueCode(faker, usedCodes, $"T{tenant.Code}");
                    var roleCreated = faker.Date.Between(tenant.CreatedAt, DateTime.UtcNow);
                    var isDeleted = faker.Random.Float() < RoleDeleteRate;

                    tenantRoles.Add(
                        new Role
                        {
                            Id = Guid.NewGuid(),
                            NameEn = template[0],
                            NameAr = template[1],
                            Code = roleCode,
                            DescriptionEn = $"Responsible for {template[0].ToLower()} duties",
                            DescriptionAr = $"مسؤول عن مهام {template[1]}",
                            TenantId = tenant.Id,
                            IsSystem = false,
                            IsDeletable = true,
                            IsActive = !isDeleted,
                            IsDeleted = isDeleted,
                            DeletedAt = isDeleted
                                ? faker.Date.Between(roleCreated.AddMonths(1), DateTime.UtcNow)
                                : null,
                            Priority = faker.Random.Int(1, 500),
                            CreatedAt = roleCreated,
                        }
                    );
                }

                // Fill remaining with random roles
                var remaining = RolesPerTenant - tenantRoles.Count;
                for (var rr = 0; rr < remaining; rr++)
                {
                    var roleCode = GenerateUniqueCode(faker, usedCodes, $"T{tenant.Code}");
                    var roleCreated = faker.Date.Between(tenant.CreatedAt, DateTime.UtcNow);
                    tenantRoles.Add(
                        new Role
                        {
                            Id = Guid.NewGuid(),
                            NameEn = faker.Name.JobTitle(),
                            NameAr = faker.Name.JobTitle(),
                            Code = roleCode,
                            TenantId = tenant.Id,
                            IsSystem = false,
                            IsDeletable = true,
                            IsActive = true,
                            Priority = faker.Random.Int(10, 800),
                            CreatedAt = roleCreated,
                        }
                    );
                }

                chunkRoles.AddRange(tenantRoles);

                // ─── Assign permissions to roles ───
                var activeRoles = tenantRoles.Where(r => !r.IsDeleted).ToList();
                foreach (var role in activeRoles)
                {
                    var permCount = role.IsTenantSuperAdmin
                        ? allPermissions.Count
                        : faker.Random.Int(2, Math.Min(allPermissions.Count, 20));
                    var selectedPerms = role.IsTenantSuperAdmin
                        ? allPermissions
                        : faker.PickRandom(allPermissions, permCount).ToList();

                    foreach (var perm in selectedPerms)
                    {
                        chunkRolePerms.Add(
                            new RolePermission
                            {
                                Id = Guid.NewGuid(),
                                RoleId = role.Id,
                                PermissionId = perm.Id,
                                ScopeOverride = "own_tenant",
                                RestrictedFieldsJson = "[]",
                                IsActive = true,
                                CreatedAt = role.CreatedAt,
                            }
                        );
                    }
                }

                // ─── RoleMenuItems ───
                if (menuItems.Count > 0)
                {
                    foreach (var role in activeRoles.Take(10))
                    {
                        var menuCount = faker.Random.Int(3, Math.Min(menuItems.Count, 10));
                        var selectedMenus = faker.PickRandom(menuItems, menuCount);
                        foreach (var menuId in selectedMenus)
                        {
                            chunkRoleMenuItems.Add(
                                new RoleMenuItem
                                {
                                    Id = Guid.NewGuid(),
                                    RoleId = role.Id,
                                    MenuItemId = menuId,
                                    IsVisible = true,
                                    IsActive = true,
                                    CreatedAt = role.CreatedAt,
                                }
                            );
                        }
                    }
                }

                // ─── Create Admins ───
                var tenantAdmins = new List<Admin>(AdminsPerTenant);
                for (var a = 0; a < AdminsPerTenant; a++)
                {
                    var adminCreated = faker.Date.Between(tenant.CreatedAt, DateTime.UtcNow);
                    var isDeleted = faker.Random.Float() < AdminDeleteRate;

                    tenantAdmins.Add(
                        new Admin
                        {
                            Id = Guid.NewGuid(),
                            Username = $"t{tenant.Code.ToLower()}_u{a + 1:D3}",
                            Email = faker.Internet.Email(),
                            FirstName = faker.Name.FirstName(),
                            LastName = faker.Name.LastName(),
                            PhoneNumber = faker.Phone.PhoneNumber("+2##########"),
                            PasswordHash = hashedPassword,
                            TenantId = tenant.Id,
                            IsSuperAdmin = false,
                            IsProtected = a == 0, // ONLY the first admin is protected
                            IsActive = !isDeleted && faker.Random.Float() > AdminInactiveRate,
                            IsDeleted = isDeleted,
                            DeletedAt = isDeleted
                                ? faker.Date.Between(adminCreated.AddDays(30), DateTime.UtcNow)
                                : null,
                            IsTwoFactorEnabled = faker.Random.Bool(0.15f),
                            FailedLoginAttempts = faker.Random.Int(0, 5),
                            LastLoginAt = faker.Date.Recent(60),
                            PasswordLastChanged = faker.Date.Recent(180),
                            CreatedAt = adminCreated,
                        }
                    );
                }
                chunkAdmins.AddRange(tenantAdmins);

                // ─── Multi-Role Assignment (1-5 roles per admin) ───
                // ─── Multi-Role Assignment ───
                var activeAdmins = tenantAdmins.Where(a => !a.IsDeleted).ToList();
                foreach (var admin in activeAdmins)
                {
                    if (admin.IsProtected)
                    {
                        // 1. The Protected Super Admin gets ONLY the Super Admin Role
                        chunkAdminRoles.Add(
                            new AdminRole
                            {
                                Id = Guid.NewGuid(),
                                AdminId = admin.Id,
                                RoleId = tenantSuperRole.Id,
                                TenantId = tenant.Id,
                                InheritToChildren = true, // Super Admin always inherits
                                IsActive = true,
                                CreatedAt = admin.CreatedAt,
                            }
                        );
                    }
                    else
                    {
                        // 2. Normal Admins get 1-5 random roles (EXCLUDING the Super Admin role)
                        var normalRoles = activeRoles
                            .Where(r => r.Id != tenantSuperRole.Id)
                            .ToList();
                        if (normalRoles.Count > 0)
                        {
                            var roleCount = faker.Random.Int(1, Math.Min(5, normalRoles.Count));
                            var assignedRoles = faker.PickRandom(normalRoles, roleCount);
                            foreach (var role in assignedRoles)
                            {
                                chunkAdminRoles.Add(
                                    new AdminRole
                                    {
                                        Id = Guid.NewGuid(),
                                        AdminId = admin.Id,
                                        RoleId = role.Id,
                                        TenantId = tenant.Id,
                                        InheritToChildren = faker.Random.Bool(0.2f),
                                        IsActive = true,
                                        CreatedAt = faker.Date.Between(
                                            admin.CreatedAt,
                                            DateTime.UtcNow
                                        ),
                                    }
                                );
                            }
                        }
                    }
                }
            }

            // Batch insert this chunk
            await BatchInsertAsync(
                context,
                chunkRoles,
                logger,
                $"roles (chunk {chunkIdx + 1}/{tenantChunks.Count})",
                ct
            );
            await BatchInsertAsync(
                context,
                chunkRolePerms,
                logger,
                $"role perms (chunk {chunkIdx + 1})",
                ct
            );
            await BatchInsertAsync(
                context,
                chunkRoleMenuItems,
                logger,
                $"role menu items (chunk {chunkIdx + 1})",
                ct
            );
            await BatchInsertAsync(
                context,
                chunkAdmins,
                logger,
                $"admins (chunk {chunkIdx + 1})",
                ct
            );
            await BatchInsertAsync(
                context,
                chunkAdminRoles,
                logger,
                $"admin roles (chunk {chunkIdx + 1})",
                ct
            );

            totalRoles += chunkRoles.Count;
            totalAdmins += chunkAdmins.Count;
            totalAdminRoles += chunkAdminRoles.Count;
            totalRolePerms += chunkRolePerms.Count;
            totalRoleMenuItems += chunkRoleMenuItems.Count;

            logger.LogInformation(
                "  Tenant chunk {Chunk}/{Total} done ({Admins} admins, {Roles} roles)",
                chunkIdx + 1,
                tenantChunks.Count,
                chunkAdmins.Count,
                chunkRoles.Count
            );
        }

        logger.LogInformation(
            "[4/7] ✓ Tenant content seeded (Roles={R}, Admins={A}, AdminRoles={AR}, RolePerms={RP}, MenuItems={MI})",
            totalRoles,
            totalAdmins,
            totalAdminRoles,
            totalRolePerms,
            totalRoleMenuItems
        );
    }

    // ═══════════════════════════════════════════════════════════════
    //  5. AUDIT LOGS
    // ═══════════════════════════════════════════════════════════════

    private static async Task SeedAuditLogsAsync(
        IdentityDbContext context,
        List<Admin> systemAdmins,
        List<Tenant> tenants,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation("[5/7] Seeding {Count} audit log entries...", AuditLogCount);

        var eventTypes = new[]
        {
            AuditEventTypes.Request,
            AuditEventTypes.Login,
            AuditEventTypes.LoginFailed,
            AuditEventTypes.Logout,
            AuditEventTypes.Create,
            AuditEventTypes.Update,
            AuditEventTypes.Delete,
            AuditEventTypes.RoleAssigned,
            AuditEventTypes.PermissionGranted,
            AuditEventTypes.PasswordChange,
            AuditEventTypes.TenantAccess,
            AuditEventTypes.AccessDenied,
            AuditEventTypes.Error,
        };

        var httpMethods = new[] { "GET", "POST", "PUT", "DELETE", "PATCH" };
        var endpoints = new[]
        {
            "/api/admins",
            "/api/roles",
            "/api/tenants",
            "/api/permissions",
            "/api/auth/login",
            "/api/auth/logout",
            "/api/dashboard",
            "/api/audit-logs",
            "/api/notifications",
            "/api/settings",
        };
        var entityTypes = new[]
        {
            "Admin",
            "Role",
            "Tenant",
            "Permission",
            "RolePermission",
            "AdminRole",
        };
        var userAgents = new[]
        {
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36",
            "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36",
            "PostmanRuntime/7.32.3",
            "Mozilla/5.0 (iPhone; CPU iPhone OS 16_0 like Mac OS X)",
        };

        var logs = new List<AuditLog>(AuditLogCount);
        var activeTenants = tenants.Where(t => !t.IsDeleted).ToList();

        for (var i = 0; i < AuditLogCount; i++)
        {
            var eventType = faker.PickRandom(eventTypes);
            var isRequest = eventType == AuditEventTypes.Request;
            var isSuccess = faker.Random.Float() > 0.05;
            var tenant = faker.PickRandom(activeTenants);
            var adminId = faker.Random.Bool(0.2f) ? (Guid?)faker.PickRandom(systemAdmins).Id : null;

            logs.Add(
                new AuditLog
                {
                    Id = Guid.NewGuid(),
                    EventType = eventType,
                    HttpMethod = isRequest ? faker.PickRandom(httpMethods) : null,
                    Endpoint = isRequest ? faker.PickRandom(endpoints) : null,
                    EntityType = !isRequest ? faker.PickRandom(entityTypes) : null,
                    EntityId = !isRequest ? Guid.NewGuid().ToString() : null,
                    UserId = adminId,
                    TenantId = tenant.Id,
                    Username = faker.Internet.UserName(),
                    IsAdmin = true,
                    IpAddress = faker.Internet.IpAddress().ToString(),
                    UserAgent = faker.PickRandom(userAgents),
                    CorrelationId = Guid.NewGuid().ToString("N")[..16],
                    StatusCode = isRequest
                        ? faker.PickRandom(200, 201, 204, 400, 401, 403, 404, 500)
                        : null,
                    DurationMs = isRequest ? faker.Random.Long(5, 3000) : null,
                    IsSuccess = isSuccess,
                    ErrorMessage = !isSuccess ? faker.Lorem.Sentence(5) : null,
                    Timestamp = faker.Date.Between(
                        DateTime.UtcNow.AddYears(-HistoryYears),
                        DateTime.UtcNow
                    ),
                }
            );
        }

        await BatchInsertAsync(context, logs, logger, "audit logs", ct);
        logger.LogInformation("[5/7] ✓ Audit logs seeded");
    }

    // ═══════════════════════════════════════════════════════════════
    //  6. NOTIFICATIONS
    // ═══════════════════════════════════════════════════════════════

    private static async Task SeedNotificationsAsync(
        IdentityDbContext context,
        List<Tenant> tenants,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation("[6/7] Seeding notifications...");

        // Get a sample of admin IDs
        var adminSample = await context
            .Admins.AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId != null)
            .OrderBy(a => a.Id)
            .Take(5000) // Sample 5k admins for notifications
            .Select(a => new { a.Id, a.TenantId })
            .ToListAsync(ct);

        var notifications = new List<UserNotification>();
        var preferences = new List<NotificationPreference>();
        var notifTitles = new[]
        {
            "Role updated",
            "New admin added",
            "Password changed",
            "Login from new device",
            "Tenant settings changed",
            "Permissions modified",
            "System maintenance scheduled",
            "Welcome to SCRIPE",
            "Security alert",
            "Backup completed",
        };
        var types = Enum.GetValues<NotificationType>();
        var categories = Enum.GetValues<NotificationCategory>();
        var channels = Enum.GetValues<NotificationChannel>();

        foreach (var admin in adminSample)
        {
            var notifCount = faker.Random.Int(1, NotificationsPerAdmin);
            for (var n = 0; n < notifCount; n++)
            {
                var createdAt = faker.Date.Recent(365);
                var isRead = faker.Random.Bool(0.6f);
                notifications.Add(
                    new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = admin.Id,
                        TenantId = admin.TenantId,
                        Title = faker.PickRandom(notifTitles),
                        Body = faker.Lorem.Sentence(10),
                        Type = faker.PickRandom(types),
                        Category = faker.PickRandom(categories),
                        IsRead = isRead,
                        ReadAt = isRead ? faker.Date.Between(createdAt, DateTime.UtcNow) : null,
                        ActionUrl = faker.Random.Bool(0.4f)
                            ? $"/admin/{faker.PickRandom("users", "roles", "tenants")}/{Guid.NewGuid()}"
                            : null,
                        CreatedAt = createdAt,
                    }
                );
            }

            // Notification preferences (1 per channel-category combo, sample)
            if (faker.Random.Bool(0.3f))
            {
                var channel = faker.PickRandom(channels);
                var category = faker.PickRandom(categories);
                preferences.Add(
                    new NotificationPreference
                    {
                        Id = Guid.NewGuid(),
                        UserId = admin.Id,
                        Channel = channel,
                        Category = category,
                        Enabled = faker.Random.Bool(0.8f),
                        QuietHoursStart = faker.Random.Bool(0.2f) ? new TimeSpan(22, 0, 0) : null,
                        QuietHoursEnd = faker.Random.Bool(0.2f) ? new TimeSpan(8, 0, 0) : null,
                    }
                );
            }
        }

        await BatchInsertAsync(context, notifications, logger, "notifications", ct);
        await BatchInsertAsync(context, preferences, logger, "notification preferences", ct);
        logger.LogInformation(
            "[6/7] ✓ Notifications seeded ({Notifs} notifications, {Prefs} preferences)",
            notifications.Count,
            preferences.Count
        );
    }

    // ═══════════════════════════════════════════════════════════════
    //  7. WEBHOOKS
    // ═══════════════════════════════════════════════════════════════

    private static async Task SeedWebhooksAsync(
        IdentityDbContext context,
        List<Tenant> tenants,
        Faker faker,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation("[7/7] Seeding webhook subscriptions...");

        // Only larger root tenants get webhooks
        var rootTenants = tenants
            .Where(t => !t.IsDeleted && t.ParentTenantId == null)
            .Take(20)
            .ToList();
        var webhooks = new List<WebhookSubscription>();

        foreach (var tenant in rootTenants)
        {
            var whCount = faker.Random.Int(1, 4);
            for (var w = 0; w < whCount; w++)
            {
                var createdAt = faker.Date.Between(tenant.CreatedAt, DateTime.UtcNow);
                var totalDeliveries = faker.Random.Long(100, 50_000);
                var successRate = faker.Random.Float(0.85f, 0.99f);

                webhooks.Add(
                    new WebhookSubscription
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenant.Id,
                        Scope = faker.Random.Bool(0.5f) ? Core.Domain.Enums.WebhookScope.TenantWithChildren : Core.Domain.Enums.WebhookScope.TenantOnly,
                        Url = $"https://{faker.Internet.DomainName()}/webhooks/scripe",
                        Description = $"Integration: {faker.Commerce.ProductName()}",
                        Events = faker.PickRandom(WebhookEvents, faker.Random.Int(1, 4)).ToArray(),
                        Secret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                        MaxRetries = faker.PickRandom(3, 5),
                        ConsecutiveFailures = faker.Random.Int(0, 3),
                        MaxConsecutiveFailures = 10,
                        LastDeliveryAt = faker.Date.Recent(7),
                        LastDeliveryStatus = faker.PickRandom(
                            "200 OK",
                            "201 Created",
                            "Timeout",
                            "500 Internal Server Error"
                        ),
                        TotalDeliveries = totalDeliveries,
                        SuccessfulDeliveries = (long)(totalDeliveries * successRate),
                        FailedDeliveries = (long)(totalDeliveries * (1 - successRate)),
                        IsActive = true,
                        CreatedAt = createdAt,
                    }
                );
            }
        }

        await BatchInsertAsync(context, webhooks, logger, "webhooks", ct);
        logger.LogInformation("[7/7] ✓ Webhooks seeded ({Count} subscriptions)", webhooks.Count);
    }

    // ═══════════════════════════════════════════════════════════════
    //  HELPERS
    // ═══════════════════════════════════════════════════════════════

    private static TenantSettings CreateTenantSettings(
        Guid tenantId,
        Faker faker,
        DateTime createdAt
    )
    {
        return new TenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            MaxAdmins = faker.PickRandom(-1, 50, 100, 200, 500),
            MaxRoles = faker.PickRandom(-1, 20, 50, 100),
            MaxSubTenants = faker.PickRandom(-1, 5, 10, 20),
            PasswordMinLength = faker.PickRandom(6, 8, 10, 12),
            PasswordRequireUppercase = faker.Random.Bool(0.7f),
            PasswordRequireNumber = faker.Random.Bool(0.8f),
            PasswordRequireSpecial = faker.Random.Bool(0.3f),
            PasswordExpiryDays = faker.PickRandom<int?>(null, 30, 60, 90, 180),
            LoginLockoutThreshold = faker.PickRandom(3, 5, 10),
            LoginLockoutMinutes = faker.PickRandom(5, 15, 30, 60),
            Require2FA = faker.Random.Bool(0.15f),
            AuditRetentionDays = faker.PickRandom(30, 60, 90, 180, 365),
            AuditEnabled = faker.Random.Bool(0.95f),
            PrimaryColor = faker.PickRandom(ThemeColors),
            CompanyName = faker.Company.CompanyName(),
            IsActive = true,
            CreatedAt = createdAt,
        };
    }

    private static string GenerateUniqueCode(Faker faker, HashSet<string> usedCodes, string prefix)
    {
        string code;
        do
        {
            code = $"{prefix}_{faker.Random.AlphaNumeric(6).ToUpperInvariant()}";
        } while (!usedCodes.Add(code));

        return code;
    }

    private static async Task BatchInsertAsync<T>(
        IdentityDbContext context,
        List<T> entities,
        ILogger logger,
        string label,
        CancellationToken ct
    )
        where T : class
    {
        if (entities.Count == 0)
            return;

        for (var i = 0; i < entities.Count; i += BatchSize)
        {
            var batch = entities.Skip(i).Take(BatchSize).ToList();
            await context.Set<T>().AddRangeAsync(batch, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
        }

        logger.LogDebug("  Batch inserted {Count} {Label}", entities.Count, label);
    }
}
