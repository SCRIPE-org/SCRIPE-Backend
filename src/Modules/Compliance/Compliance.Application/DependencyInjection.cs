using System.Reflection;
using Compliance.Application.Services;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Compliance.Application;

/// <summary>
/// Compliance Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Compliance Application services (for mediator assembly scanning)
    /// </summary>
    public static IServiceCollection AddComplianceApplication(this IServiceCollection services)
    {
        // Register webhook events
        services.AddSingleton<
            Core.Application.Abstractions.IWebhookEventCatalog,
            ComplianceWebhookEventCatalog
        >();

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, ComplianceEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, ComplianceEntityExistenceChecker>();

        // ── Compliance Report & Dashboard Dataset Builders ───────────────────
        services.AddScoped<ComplianceDashboardDatasetBuilder>();
        services.AddScoped<ComplianceReportDatasetBuilder>();

        return services;
    }

    /// <summary>
    /// Get assembly for mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
