using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Venue.Application;
using Venue.Application.Abstractions;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.BackgroundJobs;
using Venue.Infrastructure.CrossModule;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;
using Venue.Infrastructure.Persistence.Seeding;
using Venue.Infrastructure.Providers;

namespace Venue.Infrastructure
{
    /// <summary>
    /// Represents the DependencyInjection type.
    /// </summary>
    public static class DependencyInjection
    {
        public static IServiceCollection AddVenueModule(
            this IServiceCollection services,
            IConfiguration configuration
        )
        {
            // Register Application layer
            services.AddVenueApplication();

            // Multi-Database Architecture for sovereign Venue module
            services.AddModuleMultiProviderDatabase<
                VenueDbContext,
                SqlServerVenueDbContext,
                OracleVenueDbContext,
                PostgreSqlVenueDbContext
            >(configuration, "Venue");

            // Register Venue context in outbox processing
            services.AddOutboxProcessing<VenueDbContext>();

            // Register Units of Work
            services.AddScoped<VenueUnitOfWork>();
            services.AddScoped<IVenueUnitOfWork>(sp => sp.GetRequiredService<VenueUnitOfWork>());

            // Repositories — Physical facilities & venues
            services.AddScoped<IVenueProfileRepository, VenueProfileRepository>();
            services.AddScoped<IFacilityRepository, FacilityRepository>();
            services.AddScoped<
                IFacilityResourceProfileRepository,
                FacilityResourceProfileRepository
            >();
            services.AddScoped<IFacilityResourceProfileReader, FacilityResourceProfileReader>();

            // Repositories — Scheduling & resources
            services.AddScoped<ISchedulableResourceRepository, SchedulableResourceRepository>();
            services.AddScoped<IAvailabilityCalendarRepository, AvailabilityCalendarRepository>();
            services.AddScoped<IAvailabilityWindowRepository, AvailabilityWindowRepository>();
            services.AddScoped<IAvailabilityExceptionRepository, AvailabilityExceptionRepository>();
            services.AddScoped<IBlackoutRepository, BlackoutRepository>();
            services.AddScoped<IMaintenanceBlockRepository, MaintenanceBlockRepository>();
            services.AddScoped<IVenueAttentionRepository, VenueAttentionRepository>();

            // Repositories — Booking lifecycle
            services.AddScoped<IReservationRepository, ReservationRepository>();
            services.AddScoped<IBookingRequestRepository, BookingRequestRepository>();
            services.AddScoped<IBookingHoldRepository, BookingHoldRepository>();
            services.AddScoped<
                IResourceCapacityBucketRepository,
                ResourceCapacityBucketRepository
            >();
            services.AddScoped<ICapacityLedgerEntryRepository, CapacityLedgerEntryRepository>();
            services.AddScoped<IBookingStatusHistoryRepository, BookingStatusHistoryRepository>();
            services.AddScoped<
                IBookingIdempotencyRecordRepository,
                BookingIdempotencyRecordRepository
            >();
            services.AddScoped<
                Core.Application.Idempotency.IIdempotencyReceiptPurger,
                Venue.Infrastructure.Services.VenueBookingIdempotencyReceiptPurger
            >();
            services.AddScoped<
                IGuestReservationAccessRepository,
                GuestReservationAccessRepository
            >();

            // Background jobs
            services.AddScoped<VenueSoftDeleteCleanupJob>();
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<VenueSoftDeleteCleanupJob>()
            );

            services.AddScoped<BookingHoldExpiryJob>();
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<BookingHoldExpiryJob>()
            );

            services.AddScoped<BookingQuotaReconciliationJob>();
            services.AddScoped<IAutoRegisteredJob>(sp =>
                sp.GetRequiredService<BookingQuotaReconciliationJob>()
            );

            // Module registration & seeder
            services.AddSingleton<IModuleRegistration>(new VenueModuleRegistration());
            services.AddSingleton<IModuleSeeder, VenueModuleSeeder>();
            services.AddScoped<IModuleDevDataSeeder, VenueDevDataSeeder>();

            // Module providers
            services.AddSingleton<IModuleFeatureProvider, VenueFeatureProvider>();
            services.AddSingleton<IModulePermissionProvider, VenuePermissionProvider>();
            services.AddSingleton<IModuleMenuProvider, VenueMenuProvider>();

            return services;
        }
    }

    internal class VenueModuleRegistration : IModuleRegistration
    {
        public void Register(ModuleRegistry registry)
        {
            registry.Register("Venue", "/api/v1/venue-profiles", "1.0");
        }
    }
}
