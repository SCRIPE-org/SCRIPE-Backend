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

        // Webhook event catalog — delegates to dedicated file (SRP)
        if (webhookRegistry is not null)
            WebhookEventCatalog.Register(webhookRegistry);

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
