using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.Events;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Authentication;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Events;
using Core.Infrastructure.Idempotency;
using Core.Infrastructure.Localization;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Core.Infrastructure.Sagas;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using MassTransit;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Oracle.EntityFrameworkCore.Infrastructure;

namespace Core.Infrastructure;

/// <summary>
/// Extension methods for registering Core.Infrastructure services
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Validates <c>Cache:RedisConnectionString</c> offline before registering Redis services so
    /// unexpanded template placeholders (e.g., <c>${{Redis.REDISHOST}}</c> from <c>.env.production</c>)
    /// or endpoint-less strings fail fast at startup with an actionable error instead of crashing
    /// later inside Hangfire or DI resolution.
    /// </summary>
    /// <param name="redisConnection">Configured <c>Cache:RedisConnectionString</c> value.</param>
    public static void ValidateRedisConnectionString(string? redisConnection)
    {
        if (string.IsNullOrWhiteSpace(redisConnection))
        {
            throw new InvalidOperationException(
                "Cache:Mode is Redis, but Cache:RedisConnectionString is not configured. "
                    + "Refusing to silently downgrade distributed cache operations to process-local memory."
            );
        }

        if (
            redisConnection.Contains("${{", StringComparison.Ordinal)
            || redisConnection.Contains("${", StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Cache:Mode is Redis, but Cache:RedisConnectionString contains unexpanded template "
                    + "placeholders (such as '${{Redis.REDISHOST}}' from '.env.production'). "
                    + "For local development, run with ASPNETCORE_ENVIRONMENT=Development "
                    + "('scripe dev backend -e development'). For Redis mode, supply a concrete host:port endpoint."
            );
        }

        var parsed = StackExchange.Redis.ConfigurationOptions.Parse(redisConnection);
        if (parsed.EndPoints.Count == 0)
        {
            throw new InvalidOperationException(
                "Cache:Mode is Redis, but Cache:RedisConnectionString specifies no valid Redis endpoints. "
                    + "Provide at least one host:port endpoint (e.g., 'localhost:6379')."
            );
        }
    }

    /// <summary>
    /// Add Core Infrastructure services to the DI container
    /// </summary>
    public static IServiceCollection AddCoreInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null
    )
    {
        // NOTE: IUnitOfWork is NOT registered here.
        // Each module registers its own IUnitOfWork with its specific DbContext
        // (e.g., Inventory, Orders, Identity). Gateway has no DbContext at all.

        // Register AuditableEntityInterceptor as SINGLETON
        // Safe because it resolves scoped IAuditService lazily via IServiceScopeFactory per invocation
        services.AddSingleton<AuditableEntityInterceptor>();
        services.AddSingleton<AuditableEntityTransactionInterceptor>();

        // Register Multi-DB Row-Level Security options, scoped context/interceptors, provisioner, and startup role verifier
        services.Configure<DatabaseOptions>(options =>
        {
            configuration.GetSection(DatabaseOptions.SectionName).Bind(options);
            if (string.IsNullOrEmpty(options.ConnectionString))
            {
                options.ConnectionString = configuration.GetConnectionString("DefaultConnection")
                    ?? "";
            }
        });
        services.Configure<RowLevelSecurityOptions>(
            configuration.GetSection(RowLevelSecurityOptions.SectionName)
        );
        services.TryAddSingleton<RlsDbContextRegistry>();
        services.TryAddSingleton<RlsPolicyRegistry>();
        services.TryAddSingleton<IRlsPolicyProvisioner, RlsPolicyProvisioner>();
        services.TryAddSingleton<RlsVerificationProbe>();
        services.TryAddSingleton<IRlsElevationScope, RlsElevationScope>();
        services.TryAddScoped<IRlsContextAccessor, RlsSessionContextAccessor>();
        services.TryAddScoped<RlsSessionStateTracker>();
        services.TryAddScoped<TenantWriteGuardInterceptor>();
        services.TryAddScoped<RlsDbConnectionInterceptor>();
        services.TryAddScoped<RlsDbTransactionInterceptor>();
        services.TryAddScoped<RlsDbCommandInterceptor>();
        services.TryAddSingleton<RlsRuntimeRoleVerifier>();
        services.AddHostedService<RlsRuntimeRoleVerifier>(sp =>
            sp.GetRequiredService<RlsRuntimeRoleVerifier>()
        );

        // Register ID Encryption Service
        services.Configure<IdEncryptionOptions>(
            configuration.GetSection(IdEncryptionOptions.SectionName)
        );
        services.TryAddSingleton<IWebhookSecretProtector, Security.AesGcmWebhookSecretProtector>();
        services.Configure<Services.WebhookRuntimeOptions>(
            configuration.GetSection(Services.WebhookRuntimeOptions.SectionName)
        );
        services.TryAddSingleton<
            IWebhookHostEnvironmentResolver,
            Services.WebhookHostEnvironmentResolver
        >();
        services.AddSingleton<IIdEncryptionService, IdEncryptionService>();

        // Preserve full multi-module DatabaseOptions (including Mode & Modules map) before registering CoreDbContext
        var rootDbOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(rootDbOptions);
        if (string.IsNullOrEmpty(rootDbOptions.ConnectionString))
        {
            rootDbOptions.ConnectionString = configuration.GetConnectionString("DefaultConnection")
                ?? "";
        }
        services.TryAddSingleton(rootDbOptions);

        // Multi-Database registration for CoreDbContext (sequence counters & platform receipts)
        services.AddModuleMultiProviderDatabase<
            CoreDbContext,
            SqlServerCoreDbContext,
            OracleCoreDbContext,
            PostgreSqlCoreDbContext
        >(configuration, "Core");

        // Register Module Receipt Context Registry and Resolver for durable idempotency
        services.AddSingleton<ModuleReceiptContextRegistry>();
        services.AddScoped<
            Core.Application.Idempotency.IModuleDbContextResolver,
            ModuleDbContextResolver
        >();
        services.AddHostedService<IdempotencyStartupValidator>();
        services.AddModuleReceiptContext<CoreDbContext>("Core");
        services.AddSingleton<IModuleSeeder, CoreModuleSeeder>();

        // Register mediator notification publishing policy.
        services.Configure<AstraFlow.Mediator.NotificationPublishOptions>(
            configuration.GetSection(AstraFlow.Mediator.NotificationPublishOptions.SectionName)
        );

        // Register CurrentUser service
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser>(sp => new CurrentUserService(
            sp.GetRequiredService<IHttpContextAccessor>(),
            sp.GetRequiredService<ILogger<CurrentUserService>>(),
            sp.GetRequiredService<IIdEncryptionService>(),
            sp.GetRequiredService<IUserPermissionCache>(),
            sp
        ));

        // Register HttpContextInfo for audit logging
        services.AddScoped<IHttpContextInfo, HttpContextInfoService>();

        // Register Audit Service
        services.AddScoped<IAuditService, AuditService>();

        // Register Notification Service
        services.AddScoped<INotificationService, NotificationService>();

        // Centralized QuestPDF license and bundled OFL fonts
        QuestPdfLicenseInitializer.Configure(configuration);
        DocumentFontRegistry.EnsureInitialized(configuration);

        // Register Sequence Generator (durable 3-DB counters via CoreDbContext) & canonical QR generator
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();

        // NOTE: IAuditLogRepository is NOT registered here.
        // It depends on IAuditDbContext (only available in Identity module).
        // Registered in Identity.Infrastructure.DependencyInjection instead.
        // Same pattern for INotificationRepository + INotificationPreferenceRepository.

        // Register Permission Checker
        services.AddScoped<IPermissionChecker, PermissionChecker>();

        // Resolve active services for the current role
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        var isMonolith = string.IsNullOrEmpty(moduleName);
        var activeServices = new List<string>();
        if (!isMonolith)
        {
            var servicesSection = configuration.GetSection(
                $"Architecture:ServerRoles:{moduleName}:Services"
            );
            if (servicesSection.Exists())
            {
                activeServices.AddRange(servicesSection.GetChildren().Select(s => s.Value!));
            }
            else
            {
                activeServices.Add(moduleName!);
                if (
                    string.Equals(moduleName, "Identity", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(moduleName, "Auth", StringComparison.OrdinalIgnoreCase)
                )
                {
                    activeServices.Add("Identity");
                    activeServices.Add("Entitlements");
                }
            }
        }

        // Register default (no-op) or HTTP-based UserPermissionCache and PermissionReader.
        if (isMonolith || activeServices.Contains("Identity", StringComparer.OrdinalIgnoreCase))
        {
            services.AddSingleton<IUserPermissionCache, NullUserPermissionCache>();
        }
        else
        {
            var identityUrl = configuration["ServiceDiscovery:Services:Identity"]
                ?? "http://localhost:5001";
            var internalKey = InternalApiKeyProvider.Resolve(configuration);

            // Register the request signer as a transient so each HttpClient factory call gets its own instance
            services.AddTransient(_ => new Security.InternalServiceRequestSigner(internalKey));

            services
                .AddHttpClient<IUserPermissionCache, HttpUserPermissionCache>(client =>
                {
                    client.BaseAddress = new Uri(identityUrl);
                })
                .AddHttpMessageHandler<Security.InternalServiceRequestSigner>()
                .AddStandardResilienceHandler();

            services
                .AddHttpClient<IPermissionReader, HttpPermissionReader>(client =>
                {
                    client.BaseAddress = new Uri(identityUrl);
                })
                .AddHttpMessageHandler<Security.InternalServiceRequestSigner>()
                .AddStandardResilienceHandler();

            services
                .AddHttpClient<
                    ICreatorSecurityAuthorityResolver,
                    HttpCreatorSecurityAuthorityResolver
                >(client =>
                {
                    client.BaseAddress = new Uri(identityUrl);
                })
                .AddHttpMessageHandler<Security.InternalServiceRequestSigner>()
                .AddStandardResilienceHandler();
        }

        // Register default (no-op / fail-closed) email and SMS senders.
        // Communication / Identity modules override these with live transport adapters when loaded.
        services.AddScoped<IEmailSender, NullEmailSender>();
        services.TryAddScoped<ISmsSender, NullSmsSender>();

        // Register ManualEmailSettings for deferred email sending
        services.Configure<Application.Features.Email.Commands.ManualEmailSettings>(
            configuration.GetSection(
                Application.Features.Email.Commands.ManualEmailSettings.SectionName
            )
        );

        // Register default DatabaseOptions from configuration (preserving ConnectionStrings:DefaultConnection fallback).
        // Module-specific AddModuleDatabase<T> registers keyed overrides.
        var defaultDbOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(defaultDbOptions);
        if (string.IsNullOrEmpty(defaultDbOptions.ConnectionString))
        {
            defaultDbOptions.ConnectionString = configuration.GetConnectionString(
                "DefaultConnection"
            ) ?? "";
        }
        services.AddSingleton(defaultDbOptions);

        // Register Data Scope Service (for permission-based data access control)
        services.AddScoped<IDataScopeService, DataScopeService>();

        // Register Option D 4-Axis Bound Grant Evaluator (pure, stateless DNF evaluator)
        services.AddSingleton<
            Core.Application.Authorization.IBoundGrantEvaluator,
            Core.Application.Authorization.BoundGrantEvaluator
        >();

        // Register default (no-op) or HTTP-based Feature Checker for edition-based feature gating.
        if (isMonolith || activeServices.Contains("Entitlements", StringComparer.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFeatureChecker, Features.NoOpFeatureChecker>();
        }
        else
        {
            var entitlementsUrl = configuration["ServiceDiscovery:Services:Entitlements"]
                ?? "http://localhost:5004";
            var internalKey = InternalApiKeyProvider.Resolve(configuration);

            // Signer may already be registered from the Identity block above; AddTransient is idempotent
            services.AddTransient(_ => new Security.InternalServiceRequestSigner(internalKey));

            services
                .AddHttpClient<IFeatureChecker, HttpFeatureChecker>(client =>
                {
                    client.BaseAddress = new Uri(entitlementsUrl);
                })
                .AddHttpMessageHandler<Security.InternalServiceRequestSigner>()
                .AddStandardResilienceHandler();
        }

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
        services.AddSingleton<IUploadService, UploadService>();
        services.AddScoped<IDownloadService, DownloadService>();
        services.AddScoped<IImageService, ImageService>();
        services.TryAddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<OwaspSpreadsheetSecurityValidator>();
        services.TryAddSingleton<SpreadsheetStreamEngine>();
        services.AddSingleton<ISpreadsheetStreamEngine>(sp =>
            sp.GetRequiredService<SpreadsheetStreamEngine>()
        );
        services.TryAddSingleton<QuestPdfDocumentRenderer>();
        services.AddSingleton<IDocumentRenderEngine, DocumentRenderEngine>();
        services.AddSingleton<IArtifactStorageService, ArtifactStorageService>();
        services.AddScoped<
            ICustomFieldBatchDataExchangeBridge,
            NoOpCustomFieldBatchDataExchangeBridge
        >();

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
            configuration.GetSection(Application.Settings.TenancySettings.SectionName)
        );

        // Register Branding Settings (platform identity — name, cookies, telemetry prefixes)
        services.Configure<Application.Settings.BrandingSettings>(
            configuration.GetSection(Application.Settings.BrandingSettings.SectionName)
        );

        // Register Signup Settings (self-service signup saga: TTLs, sweep cadence, frontend origin)
        services.Configure<Application.Settings.SignupSettings>(
            configuration.GetSection(Application.Settings.SignupSettings.SectionName)
        );

        // Register Cache Service (Memory by default, Redis optional)
        services.Configure<CacheSettings>(configuration.GetSection(CacheSettings.SectionName));
        var cacheMode = configuration[$"{CacheSettings.SectionName}:Mode"] ?? "Memory";
        var isProduction =
            environment?.IsProduction() == true
            || string.Equals(
                configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"],
                "Production",
                StringComparison.OrdinalIgnoreCase
            );

        if (isProduction && !cacheMode.Equals("Redis", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production requires Cache:Mode=Redis for distributed replay cache protection."
            );
        }

        if (cacheMode.Equals("Redis", StringComparison.OrdinalIgnoreCase))
        {
            var redisConnection = configuration[
                $"{CacheSettings.SectionName}:RedisConnectionString"
            ];
            ValidateRedisConnectionString(redisConnection);

            var instanceName = configuration[$"{CacheSettings.SectionName}:InstanceName"] ?? "app:";

            services.PostConfigure<CacheSettings>(opts => opts.InstanceName = instanceName);

            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = instanceName;
            });

            // Register ConnectionMultiplexer for advanced Redis operations (e.g. pattern deletion)
            services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(sp =>
                StackExchange.Redis.ConnectionMultiplexer.Connect(redisConnection!)
            );

            services.AddSingleton<ICacheService, RedisCacheService>();
        }
        else
        {
            // Default: In-memory cache (no Redis required)
            services.AddMemoryCache();
            services.AddDistributedMemoryCache();
            services.AddSingleton<ICacheService, MemoryCacheService>();
        }

        services.AddSingleton<INavigationCacheStampService, NavigationCacheStampService>();

        // Register Background Job Service and Email Queue
        var backgroundJobsEnabled = configuration.GetValue("BackgroundJobs:Enabled", true);
        var backgroundJobsProvider = configuration["BackgroundJobs:Provider"];
        var legacyUseHangfire = configuration.GetValue<bool>("BackgroundJobs:UseHangfire", false);
        var resolvedBackgroundJobsProvider =
            !string.IsNullOrWhiteSpace(backgroundJobsProvider) ? backgroundJobsProvider
            : legacyUseHangfire ? "Hangfire"
            : "Native";
        var useHangfire =
            backgroundJobsEnabled
            && resolvedBackgroundJobsProvider.Equals(
                "Hangfire",
                StringComparison.OrdinalIgnoreCase
            );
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

        // Register JWT Authentication for all services (Workstream 2)
        services.AddJwtAuthentication(configuration);

        // ── Event Bus (config-driven: InProcess | RabbitMQ) ──
        services.Configure<EventBusOptions>(configuration.GetSection(EventBusOptions.SectionName));
        var eventBusProvider = configuration[$"{EventBusOptions.SectionName}:Provider"]
            ?? "InProcess";

        services.AddSingleton<InProcessEventBus>(); // Always register (used as fallback)
        if (eventBusProvider.Equals("RabbitMQ", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEventBus, RabbitMqEventBus>();

            // Register MassTransit RabbitMQ integration (Workstream 3 - "Greatest ever")
            services.AddMassTransit(x =>
            {
                var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
                var prefix = string.IsNullOrEmpty(moduleName)
                    ? "monolith"
                    : moduleName.ToLowerInvariant();

                // Scan and load all local module assemblies to discover integration event types
                var assemblies = new List<System.Reflection.Assembly>
                {
                    typeof(IIntegrationEvent).Assembly,
                };
                var path = AppDomain.CurrentDomain.BaseDirectory;
                foreach (var file in Directory.GetFiles(path, "*.dll"))
                {
                    var fileName = Path.GetFileName(file);
                    if (
                        fileName.Contains("Application")
                        || fileName.Contains("Infrastructure")
                        || fileName.Contains("Core")
                    )
                    {
                        try
                        {
                            var assembly = System.Reflection.Assembly.LoadFrom(file);
                            if (!assemblies.Contains(assembly))
                            {
                                assemblies.Add(assembly);
                            }
                        }
                        catch
                        {
                            // Ignore load failures for native or unrelated DLLs
                        }
                    }
                }

                var integrationEventTypes = assemblies
                    .SelectMany(a => a.GetTypes())
                    .Where(t =>
                        typeof(IIntegrationEvent).IsAssignableFrom(t)
                        && !t.IsInterface
                        && !t.IsAbstract
                        && t != typeof(IntegrationEvent)
                    )
                    .ToList();

                // Dynamically register generic consumers for each discovered integration event
                foreach (var eventType in integrationEventTypes)
                {
                    var consumerType = typeof(IntegrationEventConsumer<>).MakeGenericType(
                        eventType
                    );
                    x.AddConsumer(consumerType);
                }

                x.UsingRabbitMq(
                    (context, cfg) =>
                    {
                        var options = configuration
                            .GetSection(EventBusOptions.SectionName)
                            .Get<EventBusOptions>()
                            ?? new EventBusOptions();
                        if (!string.IsNullOrWhiteSpace(options.RabbitMqConnectionString))
                        {
                            cfg.Host(new Uri(options.RabbitMqConnectionString));
                        }
                        else
                        {
                            if (
                                string.IsNullOrWhiteSpace(options.RabbitMqUsername)
                                || string.IsNullOrWhiteSpace(options.RabbitMqPassword)
                            )
                            {
                                throw new InvalidOperationException(
                                    "EventBus:Provider is 'RabbitMQ' without EventBus:RabbitMqConnectionString, "
                                        + "so EventBus:RabbitMqUsername and EventBus:RabbitMqPassword must be explicitly configured."
                                );
                            }

                            if (
                                !isProduction
                                || (
                                    !string.Equals(
                                        options.RabbitMqUsername,
                                        "guest",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !string.Equals(
                                        options.RabbitMqPassword,
                                        "guest",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                            )
                            {
                                cfg.Host(options.RabbitMqHost ?? "localhost", "/", h =>
                                {
                                    h.Username(options.RabbitMqUsername);
                                    h.Password(options.RabbitMqPassword);
                                });
                            }
                            else
                            {
                                throw new InvalidOperationException(
                                    "Default 'guest' RabbitMQ credentials are forbidden in Production. "
                                        + "Configure dedicated credentials via EventBus__RabbitMqUsername / EventBus__RabbitMqPassword."
                                );
                            }
                        }

                        // Use the prefix to ensure each service gets its own queues (prevent queue competing/stealing)
                        cfg.ConfigureEndpoints(
                            context,
                            new KebabCaseEndpointNameFormatter(prefix, false)
                        );
                    }
                );
            });

            // Integrate MassTransit health check with ASP.NET Core readiness/deep health checks
            services.Configure<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckServiceOptions>(
                options =>
                {
                    var check = options.Registrations.FirstOrDefault(r => r.Name == "masstransit");
                    if (check != null)
                    {
                        check.Tags.Add("ready");
                        check.Tags.Add("deep");
                    }
                }
            );
        }
        else
        {
            services.AddSingleton<IEventBus, InProcessEventBus>();
        }

        // ── Outbox Pattern ──
        // OutboxTableInitializer runs canonically once during PostBuildInitialization.InitializeDatabaseSchemasAsync().
        services.AddSingleton<OutboxContextRegistry>();
        services.AddSingleton<OutboxTableInitializer>();
        services.TryAddSingleton<IOutboxEventTypeAllowlist, OutboxEventTypeAllowlist>();
        services.TryAddSingleton<OutboxRetryScheduleTracker>(_ => new OutboxRetryScheduleTracker());
        services.TryAddSingleton<IInboxIdempotencyGuard, InboxIdempotencyGuard>();
        services.AddScoped<OutboxProcessorJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<OutboxProcessorJob>());
        services.AddScoped<OutboxCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<OutboxCleanupJob>());
        services.AddScoped<IdempotencyReceiptPurgeJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<IdempotencyReceiptPurgeJob>()
        );
        services.AddScoped<IIdempotencyReceiptPurger, RegisteredModuleReceiptPurger>();

        // ── Distributed Locking (config-driven: InMemory | Redis) ──
        var lockProvider = configuration[$"{DistributedLockOptions.SectionName}:Provider"]
            ?? "InMemory";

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
        services.AddSingleton<DevDataSeederRunner>();

        // Register Deployment Mode Validator (Workstream 1)
        services.AddHostedService<DeploymentModeValidator>();

        return services;
    }

    /// <summary>
    /// Helper method to register JWT Authentication in Core for all services (Workstream 2)
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var jwtSecret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(jwtSecret))
        {
            throw new InvalidOperationException(
                "Jwt:Secret configuration is required for JWT authentication."
            );
        }
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwtSecret));

        const string combinedScheme = "BearerOrPat";

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = combinedScheme;
                options.DefaultChallengeScheme = combinedScheme;
                options.DefaultForbidScheme = combinedScheme;
            })
            .AddPolicyScheme(combinedScheme, "JWT Bearer or Personal Access Token", options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    var auth = context.Request.Headers.Authorization.FirstOrDefault();
                    if (
                        !string.IsNullOrEmpty(auth)
                        && auth.StartsWith(
                            "Bearer " + PersonalAccessTokenDefaults.TokenPrefix,
                            StringComparison.Ordinal
                        )
                    )
                    {
                        return PersonalAccessTokenDefaults.AuthenticationScheme;
                    }

                    return JwtBearerDefaults.AuthenticationScheme;
                };
            })
            .AddScheme<AuthenticationSchemeOptions, PersonalAccessTokenAuthenticationHandler>(
                PersonalAccessTokenDefaults.AuthenticationScheme,
                _ => { }
            )
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"]
                        ?? configuration["Branding:PlatformName"]
                        ?? "SCRIPE",
                    ValidAudience = configuration["Jwt:Audience"]
                        ?? configuration["Branding:PlatformName"]
                        ?? "SCRIPE",
                    IssuerSigningKey = key,
                    ClockSkew = TimeSpan.Zero,
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;

                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    // The token is otherwise still cryptographically valid for its full
                    // remaining lifetime after a device/session revocation — see
                    // IAccountRevocationCache. Resolved from RequestServices (not constructor
                    // DI) because this options block is built once at startup, before any
                    // request/DI scope exists; Core.Infrastructure only knows the interface,
                    // the concrete cache lives in Identity.Infrastructure's own registration.
                    OnTokenValidated = async context =>
                    {
                        if (
                            !PluginTokenValidationGuard.IsRequestAllowed(
                                context.Principal,
                                context.HttpContext.Request.Path,
                                out var pluginRejectionReason
                            )
                        )
                        {
                            context.Fail(pluginRejectionReason);
                            return;
                        }

                        var accountIdClaims = context
                            .Principal?.FindAll(ClaimTypes.NameIdentifier)
                            .ToArray();
                        var iatClaims = context
                            .Principal?.FindAll(JwtRegisteredClaimNames.Iat)
                            .ToArray();
                        var preciseIatClaims = context
                            .Principal?.FindAll("scripe_iat_ms")
                            .ToArray();
                        var jtiClaims = context
                            .Principal?.FindAll(JwtRegisteredClaimNames.Jti)
                            .ToArray();

                        if (
                            accountIdClaims is not [var accountIdClaim]
                            || !Guid.TryParse(accountIdClaim.Value, out var accountId)
                            || accountId == Guid.Empty
                            || jtiClaims is not [var jtiClaim]
                            || string.IsNullOrWhiteSpace(jtiClaim.Value)
                        )
                        {
                            context.Fail(
                                "Token is missing required or unique identity or JTI claims."
                            );
                            return;
                        }

                        var hasPreciseIat = false;
                        long iatUnixMilliseconds = 0;
                        if (preciseIatClaims is { Length: > 0 })
                        {
                            if (
                                preciseIatClaims is not [var preciseIatClaim]
                                || !long.TryParse(
                                    preciseIatClaim.Value,
                                    System.Globalization.NumberStyles.None,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    out iatUnixMilliseconds
                                )
                            )
                            {
                                context.Fail("Token has invalid issuance timestamp claim.");
                                return;
                            }

                            hasPreciseIat = true;
                        }

                        var hasLegacyIat = false;
                        long iatUnixSeconds = 0;
                        if (iatClaims is { Length: > 0 })
                        {
                            if (
                                iatClaims is not [var legacyIatClaim]
                                || !long.TryParse(
                                    legacyIatClaim.Value,
                                    System.Globalization.NumberStyles.None,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    out iatUnixSeconds
                                )
                            )
                            {
                                context.Fail("Token has invalid issuance timestamp claim.");
                                return;
                            }

                            hasLegacyIat = true;
                        }

                        if (!hasPreciseIat && !hasLegacyIat)
                        {
                            context.Fail("Token is missing required issuance timestamp claim.");
                            return;
                        }

                        DateTime issuedAtUtc;
                        try
                        {
                            issuedAtUtc = hasPreciseIat
                                ? DateTimeOffset
                                    .FromUnixTimeMilliseconds(iatUnixMilliseconds)
                                    .UtcDateTime
                                : DateTimeOffset.FromUnixTimeSeconds(iatUnixSeconds).UtcDateTime;
                        }
                        catch (ArgumentOutOfRangeException)
                        {
                            context.Fail("Token has invalid issuance timestamp claim.");
                            return;
                        }

                        var impClaims = context.Principal?.FindAll("imp").ToArray();
                        var impersonatorId = Guid.Empty;
                        if (impClaims is { Length: > 0 })
                        {
                            if (
                                impClaims is not [var impClaim]
                                || !Guid.TryParse(impClaim.Value, out impersonatorId)
                                || impersonatorId == Guid.Empty
                            )
                            {
                                context.Fail("Token has invalid impersonation claim.");
                                return;
                            }
                        }

                        var revocationCache =
                            context.HttpContext.RequestServices.GetRequiredService<IAccountRevocationCache>();

                        try
                        {
                            if (
                                await revocationCache.IsTokenRevokedAsync(
                                    accountId,
                                    issuedAtUtc,
                                    context.HttpContext.RequestAborted
                                )
                            )
                            {
                                context.Fail("Token has been revoked.");
                                return;
                            }

                            if (
                                await revocationCache.IsJtiRevokedAsync(
                                    jtiClaim.Value,
                                    context.HttpContext.RequestAborted
                                )
                            )
                            {
                                context.Fail("Token has been revoked.");
                                return;
                            }

                            if (
                                impersonatorId != Guid.Empty
                                && await revocationCache.IsTokenRevokedAsync(
                                    impersonatorId,
                                    issuedAtUtc,
                                    context.HttpContext.RequestAborted
                                )
                            )
                            {
                                context.Fail("Impersonator session has been revoked.");
                            }
                        }
                        catch
                        {
                            // Revocation state is part of the authentication decision. A cache
                            // outage must not turn into an implicit allow.
                            context.Fail("Token revocation status could not be verified.");
                        }
                    },
                };
            });

        return services;
    }
}
