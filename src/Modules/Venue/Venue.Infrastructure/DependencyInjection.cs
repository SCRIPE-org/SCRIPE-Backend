using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Documents;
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
using Venue.Application.Contracts;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.BackgroundJobs;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;
using Venue.Infrastructure.Persistence.Seeding;
using Venue.Infrastructure.Providers;
using Venue.Infrastructure.Reporting;
using Venue.Infrastructure.Services;

namespace Venue.Infrastructure
{
    /// <summary>
    /// Dependency injection registration extensions for the sovereign Venue module.
    /// </summary>
    public static class DependencyInjection
    {
        /// <summary>
        /// Registers the Venue module's Application services, multi-provider persistence, outbox processing,
        /// idempotency receipt context, repositories, providers, and background jobs.
        /// </summary>
        /// <param name="services">The service collection to configure.</param>
        /// <param name="configuration">The application configuration root.</param>
        /// <returns>The updated <see cref="IServiceCollection"/> for chaining.</returns>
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

            // Register Venue context in outbox processing and unified idempotency receipts
            services.AddOutboxProcessing<VenueDbContext>();
            services.AddModuleReceiptContext<VenueDbContext>("Venue");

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
            services.AddScoped<IVenueSportsContract, VenueSportsContract>();
            services.AddScoped<
                IOperationalScopeTargetOwnershipVerifier,
                VenueOperationalScopeOwnershipVerifier
            >();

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

            // Reporting dataset providers
            services.AddScoped<IReportDatasetProvider, VenueUtilizationReportDatasetProvider>();

            return services;
        }
    }
}
