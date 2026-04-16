using System.Reflection;
using Identity.Application.Mapping;
using Identity.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Application;

/// <summary>
/// Identity Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Identity Application services (for MediatR assembly scanning)
    /// </summary>
    public static IServiceCollection AddIdentityApplication(
        this IServiceCollection services,
        Core.Application.Abstractions.IWebhookEventRegistry? webhookRegistry = null)
    {
        // Register role audit service
        services.AddScoped<IRoleAuditService, RoleAuditService>();

        // Register AutoMapper ID encryption resolvers
        services.AddTransient<AdminIdResolver>();
        services.AddTransient<AdminTenantIdResolver>();
        services.AddTransient<UserIdResolver>();
        services.AddTransient<RoleIdResolver>();
        services.AddTransient<RoleTenantIdResolver>();
        services.AddTransient<PermissionIdResolver>();
        services.AddTransient<TenantIdResolver>();
        services.AddTransient<TenantParentIdResolver>();
        services.AddTransient<AdminRoleIdResolver>();
        services.AddTransient<AdminRoleTenantIdResolver>();
        services.AddTransient<RolePermissionIdResolver>();

        // AutoMapper profiles (v16+ API requires configuration delegate)
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));

        // ═══ Webhook Event Registration ═══
        if (webhookRegistry is not null)
        {
            // Admin events
            webhookRegistry.Register("admin.created", "Admin", "New admin account created");
            webhookRegistry.Register("admin.updated", "Admin", "Admin profile or status changed");
            webhookRegistry.Register("admin.deleted", "Admin", "Admin soft-deleted");
            webhookRegistry.Register("admin.blocked", "Admin", "Admin account blocked");
            webhookRegistry.Register("admin.unblocked", "Admin", "Admin account unblocked");
            // Role events
            webhookRegistry.Register("role.created", "Role", "New role created");
            webhookRegistry.Register("role.updated", "Role", "Role permissions or name changed");
            webhookRegistry.Register("role.deleted", "Role", "Role soft-deleted");
            // Tenant events
            webhookRegistry.Register("tenant.created", "Tenant", "New tenant provisioned");
            webhookRegistry.Register("tenant.updated", "Tenant", "Tenant settings changed");
            webhookRegistry.Register("tenant.suspended", "Tenant", "Tenant suspended");
            // User events
            webhookRegistry.Register("user.created", "User", "New user registered");
            webhookRegistry.Register("user.updated", "User", "User profile changed");
            webhookRegistry.Register("user.deleted", "User", "User soft-deleted");
            // Security events
            webhookRegistry.Register("security.login_failed", "Security", "Failed login attempt");
            webhookRegistry.Register("security.account_locked", "Security", "Account locked after max attempts");
            webhookRegistry.Register("security.2fa_enabled", "Security", "Two-factor authentication enabled");
        }

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
