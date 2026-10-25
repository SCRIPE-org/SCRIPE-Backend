using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;
using Core.Application.Abstractions;

namespace Academy.Application;

/// <summary>
/// Academy Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Academy Application services.
    /// </summary>
    public static IServiceCollection AddAcademyApplication(
        this IServiceCollection services)
    {

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
