using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Media.Application;
using Media.Application.Abstractions;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using Media.Infrastructure.BackgroundJobs;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Persistence.Repositories;
using Media.Infrastructure.Providers;
using Media.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Infrastructure;

/// <summary>
/// Media module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Media module services
    /// </summary>
    public static IServiceCollection AddMediaModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddMediaApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            MediaDbContext,
            SqlServerMediaDbContext,
            OracleMediaDbContext,
            PostgreSqlMediaDbContext
        >(configuration, "Media");

        // Register Media context in the outbox processing registry
        services.AddOutboxProcessing<MediaDbContext>();

        // Register Media context for durable idempotency receipts
        services.AddModuleReceiptContext<MediaDbContext>("Media");

        // Register UnitOfWork for Media context
        services.AddScoped<IMediaUnitOfWork, MediaUnitOfWork>();
        services.AddScoped<IMediaStorageUsageReader, MediaStorageUsageReader>();

        // Register repositories
        services.AddScoped<IMediasRepository, MediasRepository>();
        services.AddScoped<IRepository<MediaFile, Guid>>(sp => new Repository<MediaFile, Guid>(
            sp.GetRequiredService<MediaDbContext>()
        ));
        services.AddScoped<IRepository<MediaFolder, Guid>>(sp => new Repository<MediaFolder, Guid>(
            sp.GetRequiredService<MediaDbContext>()
        ));
        services.AddScoped<IRepository<MediaAccessGrant, Guid>>(sp => new Repository<
            MediaAccessGrant,
            Guid
        >(sp.GetRequiredService<MediaDbContext>()));

        // Cross-module port (Core.Application.Abstractions) — lets other modules
        // (Identity, Communication, Host/API) register a file they saved via
        // IFileService/IImageService without depending on Media.Domain/Media.Application.
        services.AddScoped<IMediaFileRegistrar, MediaFileRegistrar>();

        // Cross-module port (Core.Application.Abstractions) — lets a consumer verify that a media
        // file is OWNED BY the record it is about to be referenced from, without depending on
        // Media.Domain/Media.Application. Scoped, not singleton: it resolves
        // IRepository<MediaFile, Guid>, which is itself scoped over the per-request MediaDbContext,
        // and its answer depends on that context's ambient tenant filter — a longer lifetime would
        // capture one request's tenant scope and hand it to every later caller.
        services.AddScoped<IMediaFileOwnershipReader, MediaFileOwnershipReader>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<MediaSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<MediaSoftDeleteCleanupJob>()
        );
        services.AddScoped<MediaTempStagingCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<MediaTempStagingCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new MediaModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, MediaModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.MediaDevDataSeeder>();

        // Register permission, menu, and feature providers (auto-discovered by DatabaseSeeder/FeatureSeeder at startup)
        services.AddSingleton<IModulePermissionProvider, MediaPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, MediaMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, MediaFeatureProvider>();

        return services;
    }
}

/// <summary>
/// Media module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class MediaModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Media", "/api/v1/medias", "1.0");
    }
}
