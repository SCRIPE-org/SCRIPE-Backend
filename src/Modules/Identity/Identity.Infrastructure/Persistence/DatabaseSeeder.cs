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

        // Seed SuperAdmin role if not exists
        if (!await context.Roles.AnyAsync(r => r.Code == "SUPER_ADMIN", cancellationToken))
        {
            _logger.LogInformation("Seeding SuperAdmin role and permissions...");

            // Create system permissions with bilingual names
            var permissions = new List<Permission>
            {
                // Admin Management
                CreatePermission("admins", "view", "View admins", "Admin Management", "View Admins", "عرض المسؤولين"),
                CreatePermission("admins", "create", "Create admins", "Admin Management", "Create Admins", "إنشاء مسؤول"),
                CreatePermission("admins", "update", "Update admins", "Admin Management", "Update Admins", "تعديل المسؤولين"),
                CreatePermission("admins", "delete", "Delete admins", "Admin Management", "Delete Admins", "حذف المسؤولين"),
                CreatePermission("admins", "assign_roles", "Assign roles to admins", "Admin Management", "Assign Roles", "تعيين الأدوار"),
                CreatePermission("admins", "reset_password", "Reset admin password", "Admin Management", "Reset Password", "إعادة تعيين كلمة المرور"),
                
                // Role Management
                CreatePermission("roles", "view", "View roles", "Role Management", "View Roles", "عرض الأدوار"),
                CreatePermission("roles", "create", "Create roles", "Role Management", "Create Roles", "إنشاء دور"),
                CreatePermission("roles", "update", "Update roles", "Role Management", "Update Roles", "تعديل الأدوار"),
                CreatePermission("roles", "delete", "Delete roles", "Role Management", "Delete Roles", "حذف الأدوار"),
                CreatePermission("roles", "manage_permissions", "Manage role permissions", "Role Management", "Manage Permissions", "إدارة الصلاحيات"),
                
                // Permission Management
                CreatePermission("permissions", "view", "View permissions", "Permission Management", "View Permissions", "عرض الصلاحيات"),
                CreatePermission("permissions", "create", "Create permissions", "Permission Management", "Create Permissions", "إنشاء صلاحية"),
                CreatePermission("permissions", "update", "Update permissions", "Permission Management", "Update Permissions", "تعديل الصلاحيات"),
                CreatePermission("permissions", "delete", "Delete permissions", "Permission Management", "Delete Permissions", "حذف الصلاحيات"),
                
                // Tenant Management
                CreatePermission("tenants", "view", "View tenants", "Tenant Management", "View Tenants", "عرض المستأجرين"),
                CreatePermission("tenants", "create", "Create tenants", "Tenant Management", "Create Tenants", "إنشاء مستأجر"),
                CreatePermission("tenants", "update", "Update tenants", "Tenant Management", "Update Tenants", "تعديل المستأجرين"),
                CreatePermission("tenants", "delete", "Delete tenants", "Tenant Management", "Delete Tenants", "حذف المستأجرين"),
                
                // User Management
                CreatePermission("users", "view", "View users", "User Management", "View Users", "عرض المستخدمين"),
                CreatePermission("users", "create", "Create users", "User Management", "Create Users", "إنشاء مستخدم"),
                CreatePermission("users", "update", "Update users", "User Management", "Update Users", "تعديل المستخدمين"),
                CreatePermission("users", "delete", "Delete users", "User Management", "Delete Users", "حذف المستخدمين"),
            };

            await context.Permissions.AddRangeAsync(permissions, cancellationToken);

            // Create SuperAdmin role
            var superAdminRole = new Role
            {
                Id = Guid.NewGuid(),
                Name = "Super Administrator",
                Code = "SUPER_ADMIN",
                Description = "Full system access",
                IsSystem = true,
                IsActive = true,
                Priority = 0,
                CreatedAt = DateTime.UtcNow,
            };

            // Assign all permissions to SuperAdmin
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

            // Add menu permissions if not already added
            var menuPermissions = new List<Permission>
            {
                CreatePermission("menus", "view", "View menus", "Menu Management"),
                CreatePermission("menus", "create", "Create menus", "Menu Management"),
                CreatePermission("menus", "update", "Update menus", "Menu Management"),
                CreatePermission("menus", "delete", "Delete menus", "Menu Management"),
            };

            // Only add if they don't exist
            foreach (var perm in menuPermissions)
            {
                if (!await context.Permissions.AnyAsync(p => p.Resource == perm.Resource && p.Action == perm.Action, cancellationToken))
                {
                    await context.Permissions.AddAsync(perm, cancellationToken);
                }
            }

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
