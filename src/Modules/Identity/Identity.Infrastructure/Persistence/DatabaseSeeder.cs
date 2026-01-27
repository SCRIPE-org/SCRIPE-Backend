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

            // Create system permissions
            var permissions = new List<Permission>
            {
                CreatePermission("admins", "view", "View admins", "Admin Management"),
                CreatePermission("admins", "create", "Create admins", "Admin Management"),
                CreatePermission("admins", "update", "Update admins", "Admin Management"),
                CreatePermission("admins", "delete", "Delete admins", "Admin Management"),
                CreatePermission(
                    "admins",
                    "assign_roles",
                    "Assign roles to admins",
                    "Admin Management"
                ),
                CreatePermission("roles", "view", "View roles", "Role Management"),
                CreatePermission("roles", "create", "Create roles", "Role Management"),
                CreatePermission("roles", "update", "Update roles", "Role Management"),
                CreatePermission("roles", "delete", "Delete roles", "Role Management"),
                CreatePermission(
                    "roles",
                    "manage_permissions",
                    "Manage role permissions",
                    "Role Management"
                ),
                CreatePermission(
                    "permissions",
                    "view",
                    "View permissions",
                    "Permission Management"
                ),
                CreatePermission(
                    "permissions",
                    "create",
                    "Create permissions",
                    "Permission Management"
                ),
                CreatePermission("tenants", "view", "View tenants", "Tenant Management"),
                CreatePermission("tenants", "create", "Create tenants", "Tenant Management"),
                CreatePermission("tenants", "update", "Update tenants", "Tenant Management"),
                CreatePermission("tenants", "delete", "Delete tenants", "Tenant Management"),
                CreatePermission("users", "view", "View users", "User Management"),
                CreatePermission("users", "create", "Create users", "User Management"),
                CreatePermission("users", "update", "Update users", "User Management"),
                CreatePermission("users", "delete", "Delete users", "User Management"),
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

            // Create default SuperAdmin user
            var superAdmin = new Admin
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash("P@ssw0rd"),
                FirstName = "Super",
                LastName = "Admin",
                Email = "admin@template.local",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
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
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static Permission CreatePermission(
        string resource,
        string action,
        string description,
        string category
    )
    {
        return new Permission
        {
            Id = Guid.NewGuid(),
            Resource = resource,
            Action = action,
            Description = description,
            Category = category,
            DefaultScope = "own_tenant",
            IsSystem = true,
            IsActive = true,
        };
    }
}
