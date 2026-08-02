using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace Analytics.Application;

/// <summary>
/// Analytics Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Analytics Application services.
    /// </summary>
    public static IServiceCollection AddAnalyticsApplication(
        this IServiceCollection services)
    {

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
