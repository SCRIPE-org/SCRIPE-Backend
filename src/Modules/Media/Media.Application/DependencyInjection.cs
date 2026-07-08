using System.Reflection;
using AstraFlow.Mapper;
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
        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
