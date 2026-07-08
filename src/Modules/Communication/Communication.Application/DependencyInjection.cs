using System.Reflection;
using AstraFlow.Mapper;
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

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
