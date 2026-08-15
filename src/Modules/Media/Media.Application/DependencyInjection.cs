using System.Reflection;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Media.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Application;

/// <summary>
/// Media Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Media Application services.
    /// </summary>
    public static IServiceCollection AddMediaApplication(
        this IServiceCollection services)
    {
        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, MediaEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, MediaEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
