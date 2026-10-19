using System.Reflection;
using Core.Application.Abstractions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Venue.Application
{
    /// <summary>
    /// Venue Application layer DI registration
    /// </summary>
    public static class DependencyInjection
    {
        /// <summary>
        /// Add Venue Application services.
        /// </summary>
        public static IServiceCollection AddVenueApplication(this IServiceCollection services)
        {
            // ── Entity-Type Registries ────────────
            services.AddSingleton<IEntityTypeCatalog, VenueEntityTypeCatalog>();
            services.AddSingleton<IEntityTypeCatalog, FacilityOperationsEntityTypeCatalog>();
            services.AddScoped<IEntityExistenceChecker, FacilityOperationsEntityExistenceChecker>();
            services.AddScoped<FacilityOperationalScopeGuard>();

            services.AddSingleton<IEntityTypeCatalog, ResourceSchedulingBookingEntityTypeCatalog>();
            services.AddScoped<IEntityExistenceChecker, ResourceSchedulingBookingEntityExistenceChecker>();

            // ── Booking / Scheduling Core Services ────────────
            services.AddScoped<AvailabilityProjectionResolver>();
            services.AddScoped<IAvailabilityProjectionResolver>(sp => sp.GetRequiredService<AvailabilityProjectionResolver>());
            services.AddScoped<IAvailabilityDecisionResolver>(sp => sp.GetRequiredService<AvailabilityProjectionResolver>());
            services.AddScoped<ICapacityBucketAllocator, CapacityBucketAllocator>();
            services.AddScoped<ICapacityTransferCoordinator, CapacityTransferCoordinator>();
            services.AddScoped<VenueOperationalScopeGuard>();
            services.AddScoped<ResourceBlockAuthoringService>();
            services.AddScoped<ISchedulableResourceReader, SchedulableResourceReader>();
            services.AddScoped<IBookingSlotPolicyValidator, BookingSlotPolicyValidator>();
            services.AddScoped<GuestSessionTokenService>();

            return services;
        }

        /// <summary>
        /// Get assembly for SCRIPE mediator registration
        /// </summary>
        public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
    }
}
