using Core.Domain.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Idempotency;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Application;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Interfaces;
using ResourceSchedulingBooking.Infrastructure.BackgroundJobs;
using ResourceSchedulingBooking.Infrastructure.Idempotency;
using ResourceSchedulingBooking.Infrastructure.Providers;
using ResourceSchedulingBooking.Infrastructure.Persistence;
using ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ResourceSchedulingBooking.Infrastructure;

/// <summary>
/// ResourceSchedulingBooking module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add ResourceSchedulingBooking module services
    /// </summary>
    public static IServiceCollection AddResourceSchedulingBookingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Application services (mapping rules)
        services.AddResourceSchedulingBookingApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            ResourceSchedulingBookingDbContext,
            SqlServerResourceSchedulingBookingDbContext,
            OracleResourceSchedulingBookingDbContext,
            PostgreSqlResourceSchedulingBookingDbContext
        >(configuration, "ResourceSchedulingBooking");

        // Register ResourceSchedulingBooking context in the outbox processing registry
        services.AddOutboxProcessing<ResourceSchedulingBookingDbContext>();

        // Register UnitOfWork for ResourceSchedulingBooking context
        services.AddScoped<IResourceSchedulingBookingUnitOfWork, ResourceSchedulingBookingUnitOfWork>();

        // Register repositories
        services.AddScoped<ISchedulableResourceRepository, SchedulableResourceRepository>();
        services.AddScoped<IAvailabilityCalendarRepository, AvailabilityCalendarRepository>();
        services.AddScoped<IAvailabilityWindowRepository, AvailabilityWindowRepository>();
        services.AddScoped<IAvailabilityExceptionRepository, AvailabilityExceptionRepository>();
        services.AddScoped<IBlackoutRepository, BlackoutRepository>();
        services.AddScoped<IMaintenanceBlockRepository, MaintenanceBlockRepository>();
        services.AddScoped<IVenueAttentionRepository, VenueAttentionRepository>();

        // Register repositories — Slice B booking lifecycle core
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IBookingRequestRepository, BookingRequestRepository>();
        services.AddScoped<IBookingHoldRepository, BookingHoldRepository>();
        services.AddScoped<IResourceCapacityBucketRepository, ResourceCapacityBucketRepository>();
        services.AddScoped<ICapacityLedgerEntryRepository, CapacityLedgerEntryRepository>();
        services.AddScoped<IBookingStatusHistoryRepository, BookingStatusHistoryRepository>();
        services.AddScoped<IBookingIdempotencyRecordRepository, BookingIdempotencyRecordRepository>();

        // Register the module's persistence-backed idempotency store (D-09). Scoped (not
        // singleton) because it depends on the scoped DbContext via the repository above.
        services.AddScoped<IIdempotencyStore, PersistentBookingIdempotencyStore>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<ResourceSchedulingBookingSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<ResourceSchedulingBookingSoftDeleteCleanupJob>());

        // Register hold-expiry background job (T08 — Decision Register D-24/D-22/D-01; IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<BookingHoldExpiryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<BookingHoldExpiryJob>());

        // VEN-11B.2 — hourly-by-default booking quota repair. The shared job infrastructure can
        // override its CRON at BackgroundJobs:Jobs:resource-scheduling-booking-quota-reconciliation.
        services.AddScoped<BookingQuotaReconciliationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<BookingQuotaReconciliationJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new ResourceSchedulingBookingModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, ResourceSchedulingBookingModuleSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, ResourceSchedulingBookingPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, ResourceSchedulingBookingMenuProvider>();

        return services;
    }
}

/// <summary>
/// ResourceSchedulingBooking module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class ResourceSchedulingBookingModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("ResourceSchedulingBooking", "/api/v1/schedulable-resources", "1.0");
    }
}
