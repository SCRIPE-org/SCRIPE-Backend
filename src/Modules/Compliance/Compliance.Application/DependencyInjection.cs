using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Compliance.Application;

/// <summary>
/// Compliance Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Compliance Application services (for MediatR assembly scanning)
    /// </summary>
    public static IServiceCollection AddComplianceApplication(
        this IServiceCollection services)
    {
        // AutoMapper profiles (v16+ API requires configuration delegate)
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));
        // Register webhook events
        services.AddSingleton<Core.Application.Abstractions.IWebhookEventCatalog, ComplianceWebhookEventCatalog>();

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
