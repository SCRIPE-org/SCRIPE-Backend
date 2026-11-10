using AstraFlow.Diagnostics;
using AstraFlow.FluentValidation;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Diagnostics;
using Core.Application.Idempotency;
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
                configuration.GetSection(MappingOptions.SectionName)
            );
            services.Configure<ScripeAstraFlowDiagnosticsOptions>(
                configuration.GetSection(ScripeAstraFlowDiagnosticsOptions.SectionName)
            );
            services.Configure<AstraFlowValidationOptions>(
                configuration.GetSection("AstraFlow:FluentValidation")
            );
        }
        else
        {
            services.AddOptions<MappingOptions>();
            services.AddOptions<ScripeAstraFlowDiagnosticsOptions>();
            services.AddOptions<AstraFlowValidationOptions>();
        }

        // ── AstraFlow Security (Sensitive Data & Redaction Governance) ─────────
        services.AddSingleton(_ => new AstraFlowSensitiveDataPolicy());
        services.AddSingleton(sp => new AstraFlowRedactionPolicy(
            sp.GetRequiredService<AstraFlowSensitiveDataPolicy>()
        ));

        // ── Request-Scoped Idempotency Context & Engine ────────────────────────
        services.AddScoped<IIdempotencyContext, IdempotencyContext>();
        services.AddScoped(typeof(IdempotencyBehavior<,>));

        // ── AstraFlow Mediator (v1.6.0 builder-based registration) ────────────
        // ORDERING IS SECURITY-CRITICAL. Post-handler unwinds in reverse.
        // DO NOT reorder without a full security review.
        services.AddAstraFlowMediator(builder =>
        {
            // ── Pipeline Behaviors (pre-handler order) ─────────────────────
            // 1. Logging     — outermost: captures full request lifecycle
            builder.AddOpenBehavior(typeof(LoggingBehavior<,>));

            // 2. Validation  — reject invalid input before touching domain
            //                  (hydrates IdempotencyKey from IIdempotencyContext before validating)
            builder.AddOpenBehavior(typeof(ValidationBehavior<,>));

            // 3. FeatureCheck — edition/quota gate before business logic
            builder.AddOpenBehavior(typeof(FeatureCheckBehavior<,>));

            // 4. FieldRestriction — gate against writing a field the caller cannot read, before any mutation
            builder.AddOpenBehavior(typeof(FieldRestrictionEnforcementBehavior<,>));

            // 5. WebhookDispatch — fire-after-success dispatch on writes (skips idempotent replays)
            builder.AddOpenBehavior(typeof(WebhookDispatchBehavior<,>));

            // 6. Caching     — innermost: cache hit bypasses handler entirely;
            //                  mutating commands delegate through IdempotencyBehavior<,>
            builder.AddOpenBehavior(typeof(CachingBehavior<,>));

            // ── Pre-Processors (registered on IServiceCollection directly for open generic) ─
            services.AddScoped(typeof(IRequestPreProcessor<>), typeof(RequestTimingPreProcessor<>));
            services.AddScoped(typeof(IRequestPreProcessor<>), typeof(IdempotencyPreProcessor<>));

            // ── Post-Processors ────────────────────────────────────────────
            services.AddScoped(
                typeof(IRequestPostProcessor<>),
                typeof(CacheWarmingPostProcessor<>)
            );

            // ── Exception Actions ──────────────────────────────────────────
            services.AddScoped(
                typeof(IRequestExceptionAction<,,>),
                typeof(ExceptionMetricsAction<,,>)
            );

            // ── Exception Handlers ─────────────────────────────────────────
            services.AddScoped(
                typeof(IRequestExceptionHandler<,,>),
                typeof(DomainExceptionHandler<,,>)
            );

            // ── Stream Pipeline Behaviors ──────────────────────────────────
            builder.AddOpenStreamBehavior(typeof(StreamLoggingBehavior<,>));
        });

        // ── Notification publish strategy (AstraFlow v2.3.0 Concurrency Safety) ────
        // Sequential strategy is mandatory to eliminate EF Core DbContext thread-safety races
        // when multiple handlers in the same request scope access scoped repositories.
        // Continue failure policy: all handlers run even if one fails.
        // Override via appsettings.json AstraFlow:Mediator section.
        services.Configure<NotificationPublishOptions>(opts =>
        {
            opts.PublishStrategy = NotificationPublishStrategy.Sequential;
            opts.FailurePolicy = NotificationFailurePolicy.Continue;
        });

        if (configuration is not null)
        {
            // Allow appsettings.json to override the defaults above
            services.Configure<NotificationPublishOptions>(
                configuration.GetSection(NotificationPublishOptions.SectionName)
            );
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
        services.AddScoped<IConventionValueResolver<Guid, string>>(sp =>
            sp.GetRequiredService<SecureIdEncryptResolver>()
        );
        services.AddScoped<IConventionValueResolver<Guid?, string?>>(sp =>
            sp.GetRequiredService<SecureIdEncryptResolver>()
        );

        services.AddAstraFlowConventionMapping(
            catalog =>
            {
                // Global value transformer to trim all mapped string properties
                catalog.AddValueTransformer<string>(value => value?.Trim());

                // Convention mapping profiles are instantiated cleanly with parameterless constructors.
                // Dynamic member logic (e.g. ID encryption) is handled via resolvers or static delegates,
                // completely eliminating the ASP0000 temporary service provider reflection antipattern.
                foreach (var markerType in handlerAssemblyMarkerTypes)
                {
                    var profileTypes = markerType
                        .Assembly.GetTypes()
                        .Where(t =>
                            !t.IsAbstract
                            && t.IsSubclassOf(
                                typeof(AstraFlow.Mapper.Conventions.ConventionMappingProfile)
                            )
                        );

                    foreach (var profileType in profileTypes)
                    {
                        if (
                            Activator.CreateInstance(profileType)
                            is AstraFlow.Mapper.Conventions.ConventionMappingProfile profile
                        )
                        {
                            catalog.AddProfile(profile);
                        }
                    }
                }
            },
            options =>
            {
                // AstraFlow v1.6.0 StrictMode (default: true) promotes ALL convention
                // mapping findings — including AFC002 warnings (unmapped source members) —
                // to fatal errors at startup.
                //
                // Per official docs (convention-mapping.md § "Strict Mode"):
                //   "Disable it only when a transition needs warnings without failure."
                // Per troubleshooting.md § "AFC001 Or AFC002":
                //   "Add an exact member, configure Ignore(...), use Include(...),
                //    or set StrictMode = false."
                //
                // SCRIPE intentionally excludes audit fields (DeletedAt, CreatedBy, etc.),
                // navigation properties (Edition, Tenant, etc.), and sensitive fields
                // (PasswordHash, TwoFactorSecret, etc.) from DTOs by design — AFC002
                // warnings for these are expected and correct. StrictMode=false keeps
                // AFC002 as non-fatal warnings while destination-side validation
                // (AFC001, AFC010-AFC013) still applies normally.
                options.StrictMode = false;
                // AFC004 Defense (AstraFlow 2.0.0+): Disable fatal startup exception on sensitive property patterns
                // (PasswordHash, TwoFactorSecret, SecurityStamp, etc.) detected during convention scans.
                options.RequireExplicitSensitiveMemberAllow = false;
            }
        );

        // Register the base mapper (explicit rules + projections)
        services.AddAstraFlowMapper(handlerAssemblyMarkerTypes);

        // ── AstraFlow Diagnostics (v1.6.0) ─────────────────────────────────────
        var diagnosticsOptions =
            configuration
                ?.GetSection(ScripeAstraFlowDiagnosticsOptions.SectionName)
                .Get<ScripeAstraFlowDiagnosticsOptions>()
            ?? new ScripeAstraFlowDiagnosticsOptions();

        services.AddAstraFlowDiagnostics(opts =>
        {
            opts.ValidateRequestCoverage = diagnosticsOptions.ValidateRequestCoverage;
            opts.ValidateMappingCatalog = diagnosticsOptions.ValidateMappingCatalog;
            opts.IncludeInfoFindings = diagnosticsOptions.IncludeInfoFindings;

            opts.AssemblyMarkerTypes.Add(typeof(ApplicationServiceExtensions));
            foreach (var markerType in handlerAssemblyMarkerTypes)
                opts.AssemblyMarkerTypes.Add(markerType);
        });

        // ── Webhook Event Registry ─────────────────────────────────────────────
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();
        services.AddSingleton<IWebhookEventCatalog, CoreWebhookEventCatalog>();

        // ── Entity-Type Registry (stable cross-module entity keys) ─────────────
        services.AddSingleton<IEntityTypeRegistry, EntityTypeRegistry>();
        services.AddSingleton<IEntityTypeCatalog, CoreEntityTypeCatalog>();

        // ── Entity-Existence Registry (does a specific id of a registered type
        // actually exist?) — scoped, unlike the type registry above, since each
        // module's IEntityExistenceChecker needs a live per-request DbContext.
        // Modules self-register their checker(s) via AddScoped<IEntityExistenceChecker, ...>().
        services.AddScoped<IEntityExistenceRegistry, EntityExistenceRegistry>();

        // ── Entity-Lookup Registry (one page of another module's rows, for a picker) ──
        // Scoped for the same reason as the existence registry above: each module's
        // IEntityLookupProvider reads through its own per-request DbContext. Unlike that
        // registry this one DENIES rather than returning an empty page when a key is
        // unregistered, unprovided, or unpermitted -- an empty picker is a false statement.
        // Modules self-register via AddScoped<IEntityLookupProvider, ...>().
        services.AddScoped<IEntityLookupRegistry, EntityLookupRegistry>();

        // ── Entity read authorization (may this caller read THIS row?) ─────────
        // The single-record companion to the lookup registry above. Composes the
        // type registry, the caller's permissions and the existence registry, so
        // a module holding a reference to another module's record can enforce that
        // record's own read rules without depending on the owning module.
        services.AddScoped<IEntityReadAuthorizer, EntityReadAuthorizer>();

        // ── Domain Event Publisher ─────────────────────────────────────────────
        services.AddScoped<Events.IDomainEventPublisher, Events.ScripeDomainEventPublisher>();
        services.AddScoped<
            AstraFlow.Mediator.INotificationHandler<Events.DomainEventNotification<Core.Domain.Events.EntityChangeAuditCommittedEvent>>,
            Events.EntityChangeAuditCommittedEventHandler
        >();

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
