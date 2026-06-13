using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Events;
using Core.Infrastructure.Localization;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Sagas;
using Core.Infrastructure.Services;
using Core.Infrastructure.Services.Export;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Oracle.EntityFrameworkCore.Infrastructure;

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
        // NOTE: IUnitOfWork is NOT registered here.
        // Each module registers its own IUnitOfWork with its specific DbContext
        // (e.g., Inventory, Orders, Identity). Gateway has no DbContext at all.

        // Register AuditableEntityInterceptor as SINGLETON
        // Safe because it resolves scoped IAuditService lazily via IServiceScopeFactory per invocation
        services.AddSingleton<AuditableEntityInterceptor>();

        // Register ID Encryption Service
        services.Configure<IdEncryptionOptions>(
            configuration.GetSection(IdEncryptionOptions.SectionName)
        );
        services.AddSingleton<IIdEncryptionService, IdEncryptionService>();

        // Register mediator notification publishing policy.
        services.Configure<AstraFlow.Mediator.NotificationPublishOptions>(
            configuration.GetSection(AstraFlow.Mediator.NotificationPublishOptions.SectionName)
        );

        // Register CurrentUser service
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUserService>();

        // Register HttpContextInfo for audit logging
        services.AddScoped<IHttpContextInfo, HttpContextInfoService>();

        // Register Audit Service
        services.AddScoped<IAuditService, AuditService>();

        // Register Notification Service
        services.AddScoped<INotificationService, NotificationService>();

        // Register Export Service (Excel, PDF, CSV)
        services.AddSingleton<IExportService, AuditExportService>();

        // NOTE: IAuditLogRepository is NOT registered here.
        // It depends on IAuditDbContext (only available in Identity module).
        // Registered in Identity.Infrastructure.DependencyInjection instead.
        // Same pattern for INotificationRepository + INotificationPreferenceRepository.

        // Register Permission Checker
        services.AddScoped<IPermissionChecker, PermissionChecker>();

        // Register default (no-op) AdminPermissionCache.
        // The Identity module overrides this with the real implementation.
        services.AddSingleton<IAdminPermissionCache, NullAdminPermissionCache>();

        // Register default (no-op) EmailSender.
        // The Identity module overrides this with SmtpEmailSender or DevEmailSender.
        services.AddScoped<IEmailSender, NullEmailSender>();

        // Register ManualEmailSettings for deferred email sending
        services.Configure<Application.Features.Email.Commands.ManualEmailSettings>(
            configuration.GetSection(
                Application.Features.Email.Commands.ManualEmailSettings.SectionName
            )
        );

        // Register default DatabaseOptions from configuration.
        // Module-specific AddModuleDatabase<T> registers keyed overrides.
        var defaultDbOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(defaultDbOptions);
        services.AddSingleton(defaultDbOptions);

        // Register Data Scope Service (for permission-based data access control)
        services.AddScoped<IDataScopeService, DataScopeService>();

        // Register Feature Flag Service (configuration-based feature toggles)
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();

        // Register default (no-op) Feature Checker for edition-based feature gating.
        // The Entitlements module overrides this with the real implementation.
        services.AddSingleton<IFeatureChecker, Features.NoOpFeatureChecker>();

        // Register default (no-op) Quota Counter Service for resource counting.
        // The Entitlements module overrides this with the real QuotaCounterService.
        services.AddSingleton<IQuotaCounterService, Features.NoOpQuotaCounterService>();

        // Register default (no-op) Payment Gateway.
        // The Entitlements module overrides this with the real StripePaymentGateway.
        services.AddScoped<IPaymentGateway, Payment.NoOpPaymentGateway>();

        // Register Currency Exchange Service (HTTP client for open.er-api.com)
        services
            .AddHttpClient<ICurrencyExchangeService, CurrencyExchangeService>()
            .ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(10));

        // Register Geo-IP country detection (free no-key IP-geolocation fallback).
        // Drives the signup plan-picker currency localization — UX only; checkout re-validates.
        services.Configure<GeoIpOptions>(configuration.GetSection(GeoIpOptions.SectionName));
        services
            .AddHttpClient<IGeoLocationService, GeoLocationService>()
            // Hard ceiling; the effective per-request timeout is GeoIp:RequestTimeoutSeconds (linked CTS).
            .ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(15));

        // Register default (no-op) Subscription Pricing Summary.
        // The Entitlements module overrides this with the real implementation.
        services.AddScoped<ISubscriptionPricingSummary, NoOpSubscriptionPricingSummary>();

        // Register default (no-op) Subscription Dashboard Provider.
        // The Entitlements module overrides this with the real implementation.
        services.AddScoped<ISubscriptionDashboardProvider, NoOpSubscriptionDashboardProvider>();

        // Register default (no-op) Public Edition Provider for signup plan picker.
        // The Entitlements module overrides this with the real implementation.
        services.AddScoped<IPublicEditionProvider, Features.NoOpPublicEditionProvider>();

        // Register Dynamic Permission Policy Provider
        services.AddSingleton<IAuthorizationPolicyProvider, DynamicPermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Register File Services
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IUploadService, UploadService>();
        services.AddScoped<IDownloadService, DownloadService>();
        services.AddScoped<IImageService, ImageService>();

        // Register SCRIPE Localization Engine (JSON-based, replaces .resx)
        services.AddScripeLocalization(options =>
        {
            options.DefaultCulture = "en";
            options.SupportedCultures = ["en", "ar"];
            options.EnableHotReload = true;
            options.MissingKeyBehavior = MissingKeyBehavior.ReturnKey;
        });

        // Register Tenancy Settings (platform domain config)
        services.Configure<Application.Settings.TenancySettings>(
            configuration.GetSection(Application.Settings.TenancySettings.SectionName));

        // Register Branding Settings (platform identity — name, cookies, telemetry prefixes)
        services.Configure<Application.Settings.BrandingSettings>(
            configuration.GetSection(Application.Settings.BrandingSettings.SectionName));

        // Register Signup Settings (self-service signup saga: TTLs, sweep cadence, frontend origin)
        services.Configure<Application.Settings.SignupSettings>(
            configuration.GetSection(Application.Settings.SignupSettings.SectionName));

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
        var backgroundJobsEnabled = configuration.GetValue("BackgroundJobs:Enabled", true);
        var backgroundJobsProvider = configuration["BackgroundJobs:Provider"];
        var legacyUseHangfire = configuration.GetValue<bool>("BackgroundJobs:UseHangfire", false);
        var resolvedBackgroundJobsProvider = !string.IsNullOrWhiteSpace(backgroundJobsProvider)
            ? backgroundJobsProvider
            : legacyUseHangfire ? "Hangfire" : "Native";
        var useHangfire =
            backgroundJobsEnabled
            && resolvedBackgroundJobsProvider.Equals("Hangfire", StringComparison.OrdinalIgnoreCase);
        if (useHangfire)
        {
            // Hangfire-backed queue (database persisted, survives restarts)
            services.AddSingleton<IBackgroundJobService, HangfireBackgroundJobService>();
            services.AddSingleton<IEmailQueue, HangfireEmailQueue>();
            // Note: Hangfire server is configured in Program.cs (Host layer)
            // Deferred email processing is owned by the module that registers
            // EmailProcessingJob and its persistence dependencies.
        }
        else
        {
            // In-memory queue (development/simple deployments)
            services.AddSingleton<IEmailQueue, EmailQueue>();
            services.AddHostedService<EmailQueueWorker>();

            // Deferred email processing is owned by the module that registers
            // EmailProcessingJob and its persistence dependencies.
        }



        // ═══════════════════════════════════════════════════════════════
        // Phase 3: Distributed Systems Infrastructure
        // ═══════════════════════════════════════════════════════════════

        // ── Event Bus (config-driven: InProcess | RabbitMQ) ──
        services.Configure<EventBusOptions>(configuration.GetSection(EventBusOptions.SectionName));
        var eventBusProvider =
            configuration[$"{EventBusOptions.SectionName}:Provider"] ?? "InProcess";

        services.AddSingleton<InProcessEventBus>(); // Always register (used as fallback)
        if (eventBusProvider.Equals("RabbitMQ", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEventBus, RabbitMqEventBus>();
        }
        else
        {
            services.AddSingleton<IEventBus, InProcessEventBus>();
        }

        // ── Outbox Pattern ──
        services.AddSingleton<OutboxContextRegistry>();
        services.AddHostedService<OutboxTableInitializer>();
        services.AddScoped<OutboxProcessorJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<OutboxProcessorJob>());
        services.AddScoped<OutboxCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<OutboxCleanupJob>());

        // ── Distributed Locking (config-driven: InMemory | Redis) ──
        var lockProvider =
            configuration[$"{DistributedLockOptions.SectionName}:Provider"] ?? "InMemory";

        if (lockProvider.Equals("Redis", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IDistributedLock, RedisDistributedLock>();
        }
        else
        {
            services.AddSingleton<IDistributedLock, InMemoryDistributedLock>();
        }

        // ── Saga Orchestrator ──
        services.AddScoped<SagaOrchestrator>();

        // ═══════════════════════════════════════════════════════════════
        //  Phase 4: Architecture Mode Toggle (Mono ↔ Micro)
        // ═══════════════════════════════════════════════════════════════

        // ── Architecture Options ──
        services.Configure<ArchitectureOptions>(
            configuration.GetSection(ArchitectureOptions.SectionName)
        );

        // ── Service Discovery ──
        services.Configure<ServiceDiscoveryOptions>(
            configuration.GetSection(ServiceDiscoveryOptions.SectionName)
        );
        services.AddSingleton<IServiceDiscovery, ConfigServiceDiscovery>();

        // ── Module Registry ──
        services.AddSingleton<ModuleRegistry>();

        return services;
    }

}
