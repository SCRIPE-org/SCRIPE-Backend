using System.Reflection;
using Core.Application.Abstractions;
using Core.Application.Mapping;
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
    /// Add Identity Application services (for mediator assembly scanning)
    /// </summary>
    public static IServiceCollection AddIdentityApplication(
        this IServiceCollection services)
    {
        // Register role audit service
        services.AddScoped<IRoleAuditService, RoleAuditService>();

        // Register explicit DTO mapping rules
        services.AddScoped<IObjectMappingRule, IdentityMappingRule>();

        // Register webhook event catalog (auto-discovered post-build via IWebhookEventCatalog)
        services.AddSingleton<IWebhookEventCatalog, IdentityWebhookEventCatalog>();

        return services;
    }

    /// <summary>
    /// Get assembly for mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
