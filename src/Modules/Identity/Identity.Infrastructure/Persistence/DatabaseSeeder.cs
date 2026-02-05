using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Database seeder for initial data
/// </summary>
public class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(IServiceProvider serviceProvider, ILogger<DatabaseSeeder> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        // Apply pending migrations
        await context.Database.MigrateAsync(cancellationToken);

        // Seed System roles if not exists
        if (!await context.Roles.AnyAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", cancellationToken))
        {
            _logger.LogInformation("Seeding SYSTEM_SUPER_ADMIN, SYSTEM_DEFAULT roles and 33 permissions...");

            // Create system permissions with bilingual names (33 total)
            var permissions = new List<Permission>
            {
                // === ADMIN MANAGEMENT (9 permissions) ===
                CreatePermission("admins", "view", "View admins", "Admin Management", "View Admins", "عرض المشرفين"),
                CreatePermission("admins", "view_details", "View admin details", "Admin Management", "View Admin Details", "عرض تفاصيل المشرف"),
                CreatePermission("admins", "create", "Create admins", "Admin Management", "Create Admin", "إنشاء مشرف"),
                CreatePermission("admins", "update", "Update admins", "Admin Management", "Update Admin", "تعديل المشرف"),
                CreatePermission("admins", "delete", "Delete admins", "Admin Management", "Delete Admin", "حذف المشرف"),
                CreatePermission("admins", "assign_roles", "Assign roles to admins", "Admin Management", "Assign Roles", "تعيين الأدوار"),
                CreatePermission("admins", "reset_password", "Reset admin password", "Admin Management", "Reset Password", "إعادة تعيين كلمة المرور"),
                CreatePermission("admins", "bulk_activate", "Bulk activate admins", "Admin Management", "Bulk Activate", "تفعيل بالجملة"),
                CreatePermission("admins", "bulk_deactivate", "Bulk deactivate admins", "Admin Management", "Bulk Deactivate", "إلغاء التفعيل بالجملة"),
                CreatePermission("admins", "bulk_delete", "Bulk delete admins", "Admin Management", "Bulk Delete", "حذف بالجملة"),
                CreatePermission("admins", "impersonate", "Impersonate admin", "Admin Management", "Impersonate Admin", "انتحال صفة مشرف"),
                CreatePermission("admins", "transfer", "Transfer admin between tenants", "Admin Management", "Transfer Admin", "نقل مشرف"),
                
                // === ROLE MANAGEMENT (6 permissions) ===
                CreatePermission("roles", "view", "View roles", "Role Management", "View Roles", "عرض الأدوار"),
                CreatePermission("roles", "create", "Create roles", "Role Management", "Create Role", "إنشاء دور"),
                CreatePermission("roles", "update", "Update roles", "Role Management", "Update Role", "تعديل الدور"),
                CreatePermission("roles", "delete", "Delete roles", "Role Management", "Delete Role", "حذف الدور"),
                CreatePermission("roles", "manage_permissions", "Manage role permissions", "Role Management", "Manage Permissions", "إدارة الصلاحيات"),
                CreatePermission("roles", "clone", "Clone existing role", "Role Management", "Clone Role", "نسخ دور"),
                
                // === PERMISSION MANAGEMENT (1 permission - read only) ===
                CreatePermission("permissions", "view", "View permissions", "Permission Management", "View Permissions", "عرض الصلاحيات"),
                
                // === TENANT MANAGEMENT (8 permissions) ===
                CreatePermission("tenants", "view", "View tenants", "Tenant Management", "View Tenants", "عرض المستأجرين"),
                CreatePermission("tenants", "view_admins", "View tenant admins (drill-down)", "Tenant Management", "View Tenant Admins", "عرض مشرفي المستأجر"),
                CreatePermission("tenants", "view_roles", "View tenant roles (drill-down)", "Tenant Management", "View Tenant Roles", "عرض أدوار المستأجر"),
                CreatePermission("tenants", "create", "Create tenants", "Tenant Management", "Create Tenant", "إنشاء مستأجر"),
                CreatePermission("tenants", "update", "Update tenants", "Tenant Management", "Update Tenant", "تعديل المستأجر"),
                CreatePermission("tenants", "delete", "Delete tenants", "Tenant Management", "Delete Tenant", "حذف المستأجر"),
                CreatePermission("tenants", "manage_quotas", "Manage tenant quotas", "Tenant Management", "Manage Quotas", "إدارة الحصص"),
                CreatePermission("tenants", "manage_settings", "Manage tenant settings", "Tenant Management", "Manage Settings", "إدارة الإعدادات"),
                
                // === MENU MANAGEMENT (5 permissions) ===
                CreatePermission("menus", "view", "View menus", "Menu Management", "View Menus", "عرض القوائم"),
                CreatePermission("menus", "create", "Create menus", "Menu Management", "Create Menu", "إنشاء قائمة"),
                CreatePermission("menus", "update", "Update menus", "Menu Management", "Update Menu", "تعديل القائمة"),
                CreatePermission("menus", "delete", "Delete menus", "Menu Management", "Delete Menu", "حذف القائمة"),
                CreatePermission("menus", "manage_links", "Manage link pages (system only)", "Menu Management", "Manage Link Pages", "إدارة صفحات الروابط"),
                
                // === AUDIT MANAGEMENT (2 permissions) ===
                CreatePermission("audit", "view", "View audit logs", "Audit Management", "View Audit Logs", "عرض سجلات التدقيق"),
                CreatePermission("audit", "export", "Export audit logs", "Audit Management", "Export Audit Logs", "تصدير سجلات التدقيق"),
                
                // === SYSTEM MANAGEMENT (2 permissions) ===
                CreatePermission("system", "impersonate", "System-wide impersonation", "System Management", "System Impersonation", "انتحال صفة النظام"),
                CreatePermission("system", "manage_settings", "Manage system settings", "System Management", "System Settings", "إعدادات النظام"),
                
                // === TENANT SETTINGS (2 permissions) - For My Tenant Settings page ===
                CreatePermission("tenant_settings", "view", "View my tenant settings", "Tenant Settings", "View Tenant Settings", "عرض إعدادات المستأجر"),
                CreatePermission("tenant_settings", "update", "Update my tenant settings", "Tenant Settings", "Update Tenant Settings", "تعديل إعدادات المستأجر"),
            };

            await context.Permissions.AddRangeAsync(permissions, cancellationToken);

            // Create SYSTEM_SUPER_ADMIN role (all permissions, priority 0)
            var superAdminRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "System Super Admin",
                NameAr = "مدير النظام الأعلى",
                Code = "SYSTEM_SUPER_ADMIN",
                DescriptionEn = "Full system access - highest privilege",
                DescriptionAr = "وصول كامل للنظام - الصلاحية الأعلى",
                IsSystem = true,
                IsDeletable = false,
                IsActive = true,
                Priority = 0, // Highest priority
                TenantId = null, // System-level
                CreatedAt = DateTime.UtcNow,
            };

            // Assign ALL permissions to SYSTEM_SUPER_ADMIN
            foreach (var permission in permissions)
            {
                superAdminRole.RolePermissions.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = superAdminRole.Id,
                        PermissionId = permission.Id,
                        ScopeOverride = "all",
                        IsActive = true,
                    }
                );
            }

            await context.Roles.AddAsync(superAdminRole, cancellationToken);

            // Create SYSTEM_DEFAULT role (no permissions, priority 999)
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
                IsActive = true,
                Priority = 999, // Lowest priority
                TenantId = null, // System-level
                CreatedAt = DateTime.UtcNow,
            };
            // SYSTEM_DEFAULT has NO permissions

            await context.Roles.AddAsync(defaultRole, cancellationToken);

            // Create default SuperAdmin user (system-level, no tenant)
            var superAdmin = new Admin
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash("P@ssw0rd"),
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                // System admin flags
                TenantId = null, // No tenant = system level
                IsSuperAdmin = true, // Mark as super admin
            };

            superAdmin.AdminRoles.Add(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = superAdmin.Id,
                    RoleId = superAdminRole.Id,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );

            await context.Admins.AddAsync(superAdmin, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Seeding complete. SuperAdmin created with username 'superadmin'"
            );
        }

        // Seed Menu Items if not exists
        if (!await context.MenuItems.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Seeding menu items...");

            // Menu permissions are now part of the main 33 permissions seed above

            // Create menu items
            var dashboardId = Guid.NewGuid();
            var usersId = Guid.NewGuid();
            var systemId = Guid.NewGuid(); // System parent
            var adminsId = Guid.NewGuid();
            var rolesId = Guid.NewGuid();
            var tenantsId = Guid.NewGuid();
            var settingsId = Guid.NewGuid();

            var menuItems = new List<MenuItem>
            {
                // Dashboard (no permission required - visible to all authenticated)
                new MenuItem
                {
                    Id = dashboardId,
                    Slug = "dashboard",
                    Name = "nav.dashboard",
                    Href = "/",
                    Icon = "LayoutDashboard",
                    Order = 1,
                    Resource = null, // No resource = visible to all
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Users Management
                new MenuItem
                {
                    Id = usersId,
                    Slug = "users",
                    Name = "nav.users",
                    Href = "/users",
                    Icon = "Users",
                    Order = 2,
                    Resource = "users",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // System (parent menu - no route)
                new MenuItem
                {
                    Id = systemId,
                    Slug = "system",
                    Name = "nav.system",
                    Href = null, // No href = parent only
                    Icon = "Shield",
                    Order = 3,
                    Resource = null, // Visible if any child is visible
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Admins Management (child of System)
                new MenuItem
                {
                    Id = adminsId,
                    Slug = "admins",
                    Name = "nav.admins",
                    Href = "/admins",
                    Icon = "UserCog",
                    Order = 1,
                    ParentMenuItemId = systemId,
                    Resource = "admins",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Roles Management (child of System)
                new MenuItem
                {
                    Id = rolesId,
                    Slug = "roles",
                    Name = "nav.roles",
                    Href = "/roles",
                    Icon = "Shield",
                    Order = 2,
                    ParentMenuItemId = systemId,
                    Resource = "roles",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Tenants Management (child of System)
                new MenuItem
                {
                    Id = tenantsId,
                    Slug = "tenants",
                    Name = "nav.tenants",
                    Href = "/tenants",
                    Icon = "Building2",
                    Order = 3,
                    ParentMenuItemId = systemId,
                    Resource = "tenants",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Settings (parent with children)
                new MenuItem
                {
                    Id = settingsId,
                    Slug = "settings",
                    Name = "nav.settings",
                    Href = null, // No href = parent only
                    Icon = "Settings",
                    Order = 4,
                    Resource = null,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "settings-permissions",
                    Name = "nav.permissions",
                    Href = "/settings/permissions",
                    Icon = "Key",
                    Order = 1,
                    ParentMenuItemId = settingsId,
                    Resource = "permissions",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "settings-menus",
                    Name = "nav.menus",
                    Href = "/settings/menus",
                    Icon = "Menu",
                    Order = 2,
                    ParentMenuItemId = settingsId,
                    Resource = "menus",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                // My Tenant Settings (for tenant admins to configure their tenant)
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "settings-tenant",
                    Name = "nav.tenant_settings",
                    Href = "/settings/tenant",
                    Icon = "Building",
                    Order = 3,
                    ParentMenuItemId = settingsId,
                    Resource = "tenant_settings",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                }
            };

            await context.MenuItems.AddRangeAsync(menuItems, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Menu items seeded successfully.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static Permission CreatePermission(
        string resource,
        string action,
        string description,
        string category,
        string? nameEn = null,
        string? nameAr = null
    )
    {
        return new Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            Description = description,
            Category = category,
            NameEn = nameEn ?? $"{char.ToUpper(resource[0])}{resource[1..]} - {char.ToUpper(action[0])}{action[1..]}",
            NameAr = nameAr,
            DefaultScope = "own_tenant",
            IsSystem = true,
            IsActive = true,
        };
    }
}
