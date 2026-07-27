using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace ResourceSchedulingBooking.Application;

/// <summary>
/// ResourceSchedulingBooking Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add ResourceSchedulingBooking Application services.
    /// </summary>
    public static IServiceCollection AddResourceSchedulingBookingApplication(
        this IServiceCollection services)
    {
        services.AddScoped<IObjectMappingRule, Mapping.SchedulableResourceMappingRule>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
