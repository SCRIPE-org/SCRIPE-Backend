using System.Reflection;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Authorization;
using ResourceSchedulingBooking.Application.Services;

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

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, ResourceSchedulingBookingEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, ResourceSchedulingBookingEntityExistenceChecker>();

        // Slice B: booking/hold orchestration services.
        services.AddScoped<AvailabilityProjectionResolver>();
        services.AddScoped<IAvailabilityProjectionResolver>(sp => sp.GetRequiredService<AvailabilityProjectionResolver>());
        services.AddScoped<IAvailabilityDecisionResolver>(sp => sp.GetRequiredService<AvailabilityProjectionResolver>());
        services.AddScoped<ICapacityBucketAllocator, CapacityBucketAllocator>();
        services.AddScoped<ICapacityTransferCoordinator, CapacityTransferCoordinator>();
        services.AddScoped<VenueOperationalScopeGuard>();
        services.AddScoped<ResourceBlockAuthoringService>();
        services.AddScoped<ISchedulableResourceReader, SchedulableResourceReader>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
