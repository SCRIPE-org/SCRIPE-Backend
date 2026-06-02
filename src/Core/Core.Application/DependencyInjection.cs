using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Diagnostics;
using Core.Application.Mapping.Resolvers;
using Core.Application.Security;
using Core.Application.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application;

/// <summary>
/// Extension methods for registering Core.Application services.
/// Fully upgraded to AstraFlow v1.6.0: builder-based mediator, convention mapping
/// profiles, explicit NotificationPublishOptions, stream behaviors, and
/// pre/post/exception processors.
/// </summary>
public static class ApplicationServiceExtensions
{
    /// <summary>
    /// Add Core Application services to the DI container.
    /// </summary>
    public static IServiceCollection AddCoreApplication(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        params Type[] handlerAssemblyMarkerTypes
    )
    {
        // ── Options binding ────────────────────────────────────────────────────
        if (configuration is not null)
        {
            services.Configure<MappingOptions>(
                configuration.GetSection(MappingOptions.SectionName));
            services.Configure<ScripeAstraFlowDiagnosticsOptions>(
                configuration.GetSection(ScripeAstraFlowDiagnosticsOptions.SectionName));
        }
        else
        {
            services.AddOptions<MappingOptions>();
            services.AddOptions<ScripeAstraFlowDiagnosticsOptions>();
        }

        // ── AstraFlow Mediator (v1.6.0 builder-based registration) ────────────
        // ORDERING IS SECURITY-CRITICAL. Post-handler unwinds in reverse.
        // DO NOT reorder without a full security review.
        var allAssemblyMarkerTypes = new List<Type>(handlerAssemblyMarkerTypes)
        {
            typeof(ApplicationServiceExtensions)
        };

        services.AddAstraFlowMediator(
            builder =>
            {
                // ── Pipeline Behaviors (pre-handler order) ─────────────────────
                // 1. Logging     — outermost: captures full request lifecycle
                builder.AddOpenBehavior(typeof(LoggingBehavior<,>));

                // 2. Validation  — reject invalid input before touching domain
                builder.AddOpenBehavior(typeof(ValidationBehavior<,>));

                // 3. FeatureCheck — edition/quota gate before business logic
                builder.AddOpenBehavior(typeof(FeatureCheckBehavior<,>));

                // 4. WebhookDispatch — fire-after-success dispatch on writes
                builder.AddOpenBehavior(typeof(WebhookDispatchBehavior<,>));

                // 5. Caching     — innermost: cache hit bypasses handler entirely
                builder.AddOpenBehavior(typeof(CachingBehavior<,>));

                // ── Pre-Processors (registered on IServiceCollection directly for open generic) ─
                services.AddScoped(typeof(IRequestPreProcessor<>), typeof(RequestTimingPreProcessor<>));

                // ── Post-Processors ────────────────────────────────────────────
                services.AddScoped(typeof(IRequestPostProcessor<>), typeof(CacheWarmingPostProcessor<>));

                // ── Exception Actions ──────────────────────────────────────────
                services.AddScoped(typeof(IRequestExceptionAction<,,>), typeof(ExceptionMetricsAction<,,>));

                // ── Exception Handlers ─────────────────────────────────────────
                services.AddScoped(typeof(IRequestExceptionHandler<,,>), typeof(DomainExceptionHandler<,,>));

                // ── Stream Pipeline Behaviors ──────────────────────────────────
                builder.AddOpenStreamBehavior(typeof(StreamLoggingBehavior<,>));
            },
            assemblyMarkerTypes: allAssemblyMarkerTypes.ToArray());

        // ── Notification publish strategy (explicit v1.6.0 configuration) ────
        // BoundedParallel with MaxDegreeOfParallelism=4 for throughput.
        // Continue failure policy: all handlers run even if one fails.
        // Override via appsettings.json AstraFlow:Mediator section.
        services.Configure<NotificationPublishOptions>(opts =>
        {
            opts.PublishStrategy = NotificationPublishStrategy.BoundedParallel;
            opts.MaxDegreeOfParallelism = 4;
            opts.FailurePolicy = NotificationFailurePolicy.Continue;
        });

        if (configuration is not null)
        {
            // Allow appsettings.json to override the defaults above
            services.Configure<NotificationPublishOptions>(
                configuration.GetSection(NotificationPublishOptions.SectionName));
        }

        // ── FluentValidation ───────────────────────────────────────────────────
        services.AddValidatorsFromAssemblyContaining(typeof(ApplicationServiceExtensions));
        foreach (var markerType in handlerAssemblyMarkerTypes)
        {
            services.AddValidatorsFromAssemblyContaining(markerType);
        }

        // ── DateTimeProvider ───────────────────────────────────────────────────
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // ── AstraFlow Object Mapping + Secure ID Codec ─────────────────────────
        services.AddScoped<ISecureIdCodec, ScripeSecureIdCodec>();
        // Note: SecureIdMapper is registered by AddAstraFlowMapper — no manual registration needed.

        // Register value resolvers used by convention profiles
        services.AddScoped<SecureIdEncryptResolver>();
        services.AddScoped<SecureIdEncryptNonNullableResolver>();

        services.AddAstraFlowConventionMapping(
            catalog =>
            {
                // ConventionMappingProfile subclasses that handle ID encryption require
                // IIdEncryptionService at construction time so the convention catalog can
                // be compiled once at startup (immutable, zero per-request overhead).
                //
                // We build a TEMPORARY, STARTUP-ONLY service provider here solely to
                // resolve IIdEncryptionService for profile construction. This is safe
                // because:
                //   1. ISecureIdCodec (→ IIdEncryptionService) is registered just above
                //      this block, so it is always available in the temp provider.
                //   2. The temp provider is immediately disposed; no singleton is captured.
                //   3. This runs once at application startup, not per-request.
                //
                // Profiles without an IIdEncryptionService constructor fall back to
                // Activator.CreateInstance() (parameterless construction).
#pragma warning disable ASP0000 // Startup-only, single-use temp scope — not a captive dependency
                using var tempScope = services.BuildServiceProvider().CreateScope();
#pragma warning restore ASP0000
                var codec = tempScope.ServiceProvider.GetService<IIdEncryptionService>();

                foreach (var markerType in handlerAssemblyMarkerTypes)
                {
                    var profileTypes = markerType.Assembly
                        .GetTypes()
                        .Where(t => !t.IsAbstract
                               && t.IsSubclassOf(typeof(AstraFlow.Mapper.Conventions.ConventionMappingProfile)));
                    foreach (var profileType in profileTypes)
                    {
                        AstraFlow.Mapper.Conventions.ConventionMappingProfile? profile = null;

                        if (codec is not null)
                        {
                            // Try constructor that accepts IIdEncryptionService
                            var ctor = profileType.GetConstructor(new[] { typeof(IIdEncryptionService) });
                            if (ctor is not null)
                                profile = (AstraFlow.Mapper.Conventions.ConventionMappingProfile)ctor.Invoke(new object[] { codec });
                        }

                        // Fall back to parameterless constructor (profiles with no ID encryption)
                        profile ??= Activator.CreateInstance(profileType)
                            as AstraFlow.Mapper.Conventions.ConventionMappingProfile;

                        if (profile is not null)
                            catalog.AddProfile(profile);
                    }
                }
            });
            // NOTE: AFC002 warnings (source members not mapped to destination) are logged
            // at startup. These are intentional — audit fields (DeletedAt, IsDeleted, etc.),
            // navigation properties, and sensitive fields (PasswordHash, etc.) are excluded
            // from DTOs by design. Log verbosity is controlled via MinimumLogSeverity in
            // appsettings.json (AstraFlow:Diagnostics:MinimumLogSeverity = "Error" in prod).
            // We do NOT set StrictMode=false here because that would disable the safety net
            // that catches real mapping errors (like AFC011) at startup.

        // Register the base mapper (explicit rules + projections)
        services.AddAstraFlowMapper(handlerAssemblyMarkerTypes);

        // ── AstraFlow Diagnostics (v1.6.0) ─────────────────────────────────────
        var diagnosticsOptions = configuration
            ?.GetSection(ScripeAstraFlowDiagnosticsOptions.SectionName)
            .Get<ScripeAstraFlowDiagnosticsOptions>() ?? new ScripeAstraFlowDiagnosticsOptions();

        services.AddAstraFlowDiagnostics(opts =>
        {
            opts.ValidateRequestCoverage  = diagnosticsOptions.ValidateRequestCoverage;
            opts.ValidateMappingCatalog   = diagnosticsOptions.ValidateMappingCatalog;
            opts.IncludeInfoFindings      = diagnosticsOptions.IncludeInfoFindings;

            opts.AssemblyMarkerTypes.Add(typeof(ApplicationServiceExtensions));
            foreach (var markerType in handlerAssemblyMarkerTypes)
                opts.AssemblyMarkerTypes.Add(markerType);
        });

        // ── Webhook Event Registry ─────────────────────────────────────────────
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();
        services.AddSingleton<IWebhookEventCatalog, CoreWebhookEventCatalog>();

        // ── Domain Event Publisher ─────────────────────────────────────────────
        services.AddScoped<Events.IDomainEventPublisher, Events.ScripeDomainEventPublisher>();

        // ── Memory Cache ───────────────────────────────────────────────────────
        services.AddMemoryCache();

        return services;
    }
}

/// <summary>
/// Post-build extension for initializing all webhook event catalogs.
/// Follows the same auto-discovery pattern as <see cref="Core.Infrastructure.Architecture.IModuleRegistration"/>:
/// resolves ALL <see cref="IWebhookEventCatalog"/> implementations from the final DI container
/// and lets each module self-register its events into the shared <see cref="IWebhookEventRegistry"/>.
///
/// This MUST be called after <c>WebApplication.Build()</c> so the singleton registry
/// is resolved from the final container — not from a throwaway intermediate provider.
/// </summary>
public static class WebhookCatalogInitializer
{
    /// <summary>
    /// Discovers and invokes all registered <see cref="IWebhookEventCatalog"/> implementations.
    /// </summary>
    public static void InitializeWebhookEventCatalogs(this IServiceProvider services)
    {
        var registry = services.GetRequiredService<IWebhookEventRegistry>();
        foreach (var catalog in services.GetServices<IWebhookEventCatalog>())
        {
            catalog.Register(registry);
        }
    }
}
