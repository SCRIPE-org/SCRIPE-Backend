using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Infrastructure.Architecture;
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

        // Register Field Encryption Service (dual-mode: deterministic + random AES-256)
        services.Configure<FieldEncryptionOptions>(
            configuration.GetSection(FieldEncryptionOptions.SectionName)
        );
        services.AddSingleton<IFieldEncryptionService, FieldEncryptionService>();

        // Register Key Rotation Service (zero-downtime dual-key rotation)
        services.AddSingleton<IKeyRotationService, KeyRotationService>();

        // Register Compliance Evidence Service (SOC 2, GDPR, HIPAA, ISO 27001, PCI-DSS, SOX)
        services.AddScoped<IComplianceEvidenceService, ComplianceEvidenceService>();

        // ── Phase 3B: Security Hardening Services ──

        // Register GeoIP Service (MaxMind offline resolution)
        services.Configure<GeoIpOptions>(
            configuration.GetSection(GeoIpOptions.SectionName)
        );
        services.AddSingleton<IGeoIpService, GeoIpService>();

        // Register SIEM Exporter Service (CEF/JSON export to Splunk, Elastic, file, etc.)
        services.Configure<SiemOptions>(
            configuration.GetSection(SiemOptions.SectionName)
        );
        services.AddSingleton<ISiemExporterService, SiemExporterService>();

        // Register Anomaly Detector Service (rule-based scoring)
        services.AddScoped<IAnomalyDetectorService, AnomalyDetectorService>();

        // Register Device Fingerprint Service (session trust management)
        services.AddScoped<IDeviceFingerprintService, DeviceFingerprintService>();

        // ── Phase 3C: Developer Experience Services ──

        // Register Webhook Test Service (developer portal integration testing)
        services.AddScoped<WebhookTestService>();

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

        // Register Currency Exchange Service (HTTP client for open.er-api.com)
        services
            .AddHttpClient<ICurrencyExchangeService, CurrencyExchangeService>()
            .ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(10));

        // Register default (no-op) Subscription Pricing Summary.
        // The Entitlements module overrides this with the real implementation.
        services.AddScoped<ISubscriptionPricingSummary, NoOpSubscriptionPricingSummary>();

        // Register default (no-op) Subscription Dashboard Provider.
        // The Entitlements module overrides this with the real implementation.
        services.AddScoped<ISubscriptionDashboardProvider, NoOpSubscriptionDashboardProvider>();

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

        // Register Tenancy Settings (platform domain config)
        services.Configure<Application.Settings.TenancySettings>(
            configuration.GetSection(Application.Settings.TenancySettings.SectionName));

        // Register Branding Settings (platform identity — name, cookies, telemetry prefixes)
        services.Configure<Application.Settings.BrandingSettings>(
            configuration.GetSection(Application.Settings.BrandingSettings.SectionName));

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
            // Deferred email processing is handled by a Hangfire recurring job
            // (registered in BackgroundJobsConfiguration.RegisterRecurringJobs)
        }
        else
        {
            // In-memory queue (development/simple deployments)
            services.AddSingleton<IEmailQueue, EmailQueue>();
            services.AddHostedService<EmailQueueWorker>();

            // Fallback: use BackgroundService to poll for deferred emails
            services.AddHostedService<EmailSendingWorker>();
        }

        // Register Backup Service (Gap 1.8)
        services.AddSingleton<IBackupService, DatabaseBackupService>();

        // Register Background Jobs (Gap 1.8 & 1.13)
        // NOTE: Jobs that depend on scoped repositories MUST be Scoped (not Singleton).
        // Hangfire creates a new scope per job execution, so Scoped is correct here.
        services.AddSingleton<BackgroundJobs.BackupBackgroundJob>();
        services.AddScoped<BackgroundJobs.AuditArchivalBackgroundJob>();

        // Register Background Jobs (Phase 3A: Compliance)
        services.AddScoped<IRetentionPolicyRepository, Persistence.Repositories.RetentionPolicyRepository>();
        services.AddScoped<BackgroundJobs.RetentionEnforcementJob>();
        services.AddScoped<BackgroundJobs.DsrExecutionJob>();
        services.AddSingleton<BackgroundJobs.KeyRotationJob>();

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
        services.AddScoped<OutboxInterceptor>();
        services.AddSingleton<OutboxProcessor>();
        services.AddSingleton<OutboxCleanupJob>();

        // Register OutboxDbContext (uses same connection string as main DB)
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrEmpty(connectionString))
        {
            services.AddDbContext<OutboxDbContext>(options =>
                options.UseSqlServer(connectionString)
            );
        }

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

        // ═══════════════════════════════════════════════════════════════
        //  Phase 4: Ecosystem & Scale
        // ═══════════════════════════════════════════════════════════════

        // ── Plugin Architecture ──
        services.AddScoped<Application.Abstractions.Plugins.IPluginRegistry, Services.PluginRegistryService>();
        services.AddScoped<Application.Abstractions.Plugins.IPluginSandbox, Services.PluginSandboxService>();
        services.AddScoped<Services.PluginEventDispatcher>();

        // ── Integration Framework (typed connectors + registry) ──
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.SlackConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.TeamsConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.GenericWebhookConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.ZapierConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.JiraConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.SalesforceConnector>();
        services.AddTransient<Application.Abstractions.Integrations.IIntegrationConnector, Integrations.ServiceNowConnector>();
        services.AddSingleton<Application.Abstractions.Integrations.IIntegrationRegistry, Integrations.IntegrationRegistryService>();

        // ── Workflow Engine ──
        services.AddScoped<Application.Abstractions.Workflows.IWorkflowEngine, Services.WorkflowEngineService>();
        services.AddScoped<Application.Abstractions.Workflows.IConditionEvaluator, Services.ConditionEvaluator>();
        services.AddScoped<Application.Abstractions.Workflows.IWorkflowActionExecutor, Services.WorkflowActionExecutor>();
        services.AddSingleton<BackgroundJobs.WorkflowTimeoutJob>();

        // ── Report / BI Engine ──
        services.AddSingleton<Services.ReportDataSourceRegistry>();
        services.AddScoped<Application.Abstractions.Reports.IReportEngine, Services.ReportEngine>();
        services.AddSingleton<BackgroundJobs.ScheduledReportJob>();

        // ── Bulk Operations ──
        services.AddScoped<Application.Abstractions.IBulkOperationService, Services.BulkOperationService>();

        return services;
    }
}
