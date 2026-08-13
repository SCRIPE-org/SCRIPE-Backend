using System.Reflection;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Communication.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Communication.Application;

/// <summary>
/// Communication Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Communication Application services.
    /// </summary>
    public static IServiceCollection AddCommunicationApplication(
        this IServiceCollection services)
    {
        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, CommunicationEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, CommunicationEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
