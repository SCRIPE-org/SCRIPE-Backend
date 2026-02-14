using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Localization;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Core.Infrastructure.Services.Export;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure;

/// <summary>
/// Extension methods for registering Core.Infrastructure services
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Core Infrastructure services to the DI container
    /// </summary>
    public static IServiceCollection AddCoreInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register UnitOfWork
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Register AuditableEntityInterceptor
        services.AddScoped<AuditableEntityInterceptor>();

        // Register ID Encryption Service
        services.Configure<IdEncryptionOptions>(
            configuration.GetSection(IdEncryptionOptions.SectionName)
        );
        services.AddSingleton<IIdEncryptionService, IdEncryptionService>();

        // Register CurrentUser service
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUserService>();

        // Register HttpContextInfo for audit logging
        services.AddScoped<IHttpContextInfo, HttpContextInfoService>();

        // Register Audit Service
        services.AddScoped<IAuditService, AuditService>();

        // Register Export Service (Excel, PDF, CSV)
        services.AddSingleton<IExportService, AuditExportService>();

        // Register Audit Log Repository (for reading/querying audit logs)
        services.AddScoped<IAuditLogRepository, Persistence.Repositories.AuditLogRepository>();

        // Register Permission Checker
        services.AddScoped<IPermissionChecker, PermissionChecker>();

        // Register Data Scope Service (for permission-based data access control)
        services.AddScoped<IDataScopeService, DataScopeService>();

        // Register Feature Flag Service (configuration-based feature toggles)
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();

        // Register Dynamic Permission Policy Provider
        services.AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Register File Services
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IUploadService, UploadService>();
        services.AddScoped<IDownloadService, DownloadService>();
        services.AddScoped<IImageService, ImageService>();

        // Register NEXORA Localization Engine (JSON-based, replaces .resx)
        services.AddNexoraLocalization(options =>
        {
            options.DefaultCulture = "en";
            options.SupportedCultures = ["en", "ar"];
            options.EnableHotReload = true;
            options.MissingKeyBehavior = MissingKeyBehavior.ReturnKey;
        });

        // Backward-compatible wrapper (uses the new JSON localizer under the hood)
        services.AddScoped<ILocalizationService, LocalizationService>();

        // Register Cache Service (Memory by default, Redis optional)
        services.Configure<CacheSettings>(configuration.GetSection(CacheSettings.SectionName));
        var cacheMode = configuration[$"{CacheSettings.SectionName}:Mode"] ?? "Memory";

        if (cacheMode.Equals("Redis", StringComparison.OrdinalIgnoreCase))
        {
            var redisConnection = configuration[
                $"{CacheSettings.SectionName}:RedisConnectionString"
            ];
            if (!string.IsNullOrEmpty(redisConnection))
            {
                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConnection;
                    options.InstanceName =
                        configuration[$"{CacheSettings.SectionName}:InstanceName"] ?? "app:";
                });

                // Register ConnectionMultiplexer for advanced Redis operations (e.g. pattern deletion)
                services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(sp =>
                    StackExchange.Redis.ConnectionMultiplexer.Connect(redisConnection)
                );

                services.AddSingleton<ICacheService, RedisCacheService>();
            }
            else
            {
                // Fallback to memory if Redis connection not configured
                services.AddMemoryCache();
                services.AddSingleton<ICacheService, MemoryCacheService>();
            }
        }
        else
        {
            // Default: In-memory cache (no Redis required)
            services.AddMemoryCache();
            services.AddSingleton<ICacheService, MemoryCacheService>();
        }

        // Register Background Job Service and Email Queue
        // Check if Hangfire is enabled (requires database connection)
        var useHangfire = configuration.GetValue<bool>("BackgroundJobs:UseHangfire", false);

        if (useHangfire)
        {
            // Hangfire-backed queue (database persisted, survives restarts)
            services.AddSingleton<IBackgroundJobService, HangfireBackgroundJobService>();
            services.AddSingleton<IEmailQueue, HangfireEmailQueue>();
            services.AddScoped<EmailJobProcessor>();
            // Note: Hangfire server is configured in Program.cs (Host layer)
        }
        else
        {
            // In-memory queue (development/simple deployments)
            services.AddSingleton<IEmailQueue, EmailQueue>();
            services.AddHostedService<EmailQueueWorker>();
        }

        return services;
    }
}
