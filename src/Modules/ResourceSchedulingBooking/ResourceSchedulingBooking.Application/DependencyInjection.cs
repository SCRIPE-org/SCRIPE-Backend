using System.Reflection;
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
        // NOTE: SchedulableResourceMappingRule (IObjectMappingRule) is auto-discovered by
        // AddAstraFlowMapper via assembly scanning. Do NOT register it manually here — that
        // declares each mapping pair twice and fails startup with AFD301 (duplicate-pair)
        // diagnostics.

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
