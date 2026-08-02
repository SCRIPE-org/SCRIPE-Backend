using System.Reflection;
using AstraFlow.Mapper;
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
        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
