using System.Reflection;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Integrations.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Integrations.Application;

/// <summary>
/// Integrations Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Integrations Application services.
    /// </summary>
    public static IServiceCollection AddIntegrationsApplication(
        this IServiceCollection services)
    {
        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, IntegrationsEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, IntegrationsEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
