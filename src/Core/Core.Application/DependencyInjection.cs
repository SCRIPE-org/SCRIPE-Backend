using System.Reflection;
using AstraFlow.Diagnostics;
using AstraFlow.FluentValidation;
using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Connections;
using Core.Application.Abstractions.Personnel;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Diagnostics;
using Core.Application.Features.Webhooks;
using Core.Application.Idempotency;
using Core.Application.Mapping.Resolvers;
using Core.Application.Security;
using Core.Application.Services;
using Core.Application.Services.Connections;
using Core.Domain.Abstractions;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Core.Application;

/// <summary>
/// Extension methods for registering Core.Application services.
/// Uses AstraFlow mediator registration with active assembly markers,
/// explicit pipeline configuration, convention mapping profiles, and generated mapper metadata.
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
        services.AddSingleton<
            IOperationalScopeCacheStampService,
            OperationalScopeCacheStampService
        >();

        // ── AstraFlow Mediator (generated registrations, explicit pipeline) ──
        // ORDERING IS SECURITY-CRITICAL. Post-handler unwinds in reverse.
        // DO NOT reorder without a full security review.
        var generatedMediatorRegistrarAssembly = handlerAssemblyMarkerTypes
            .Select(markerType => markerType.Assembly)
            .FirstOrDefault(assembly =>
                string.Equals(assembly.GetName().Name, "API", StringComparison.Ordinal)
            );
        Type[] mediatorAssemblyMarkers = generatedMediatorRegistrarAssembly is null
            ? [typeof(ApplicationServiceExtensions), .. handlerAssemblyMarkerTypes]
            : [];

        services.AddAstraFlowMediator(
            builder =>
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
                services.AddScoped(
                    typeof(IRequestPreProcessor<>),
                    typeof(RequestTimingPreProcessor<>)
                );
                services.AddScoped(
                    typeof(IRequestPreProcessor<>),
                    typeof(IdempotencyPreProcessor<>)
                );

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
            },
            mediatorAssemblyMarkers
        );

        if (generatedMediatorRegistrarAssembly is not null)
        {
            RegisterActiveGeneratedMediatorRegistrations(
                services,
                generatedMediatorRegistrarAssembly,
                handlerAssemblyMarkerTypes
            );
        }

        // ── Notification publish strategy (AstraFlow concurrency safety) ───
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

        // Register the base mapper before convention mapping profiles, as required by AstraFlow.
        services.AddAstraFlowMapper(handlerAssemblyMarkerTypes);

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
                // SCRIPE keeps convention mapping findings—including AFC001, AFC002,
                // AFC006, and AFC007—in diagnostics as non-fatal warnings during this
                // transition. These findings do not fail startup with StrictMode=false.
                //
                // Audit fields, navigation properties, and sensitive fields are intentionally
                // omitted from DTOs. The sensitive-member guard remains deny-by-default:
                // no permissive sensitive-member override is configured here.
                options.StrictMode = false;
            }
        );

        // Generated mapper metadata is supplemental to the runtime mapping catalog.
        // Register it after AddAstraFlowMapper and before diagnostics snapshots DI.
        services.AddAstraFlowGeneratedMapperMetadata();
        foreach (var assembly in GetGeneratedApplicationAssemblies(handlerAssemblyMarkerTypes))
        {
            InvokeGeneratedRegistration(
                services,
                assembly,
                "AstraFlow.Mapper.AstraFlowGeneratedMapperMetadataRegistration",
                "AddAstraFlowGeneratedMapperMetadata",
                "mapper metadata"
            );
        }

        // ── AstraFlow Diagnostics ──────────────────────────────────────
        var diagnosticsOptions = configuration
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

        // ── Entity-Type Registry (modules register their own IEntityTypeCatalog) ─
        services.AddSingleton<IEntityTypeRegistry, EntityTypeRegistry>();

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
        services.AddScoped<TenantCredentialUsage>();
        services.AddScoped<IEntityReadAuthorizer, EntityReadAuthorizer>();

        // ── Domain Event Publisher & Safe Outbox Type Allowlist ────────────────
        services.AddScoped<Events.IDomainEventPublisher, Events.ScripeDomainEventPublisher>();
        services.TryAddSingleton<Events.IOutboxEventTypeAllowlist, Events.OutboxEventTypeAllowlist>();

        // ── Composable Personnel & Commercial Capability Contracts ─────────────
        services.TryAddScoped<IPersonnelDirectoryReader, CompositePersonnelDirectoryReader>();
        services.TryAddScoped<ICommercialCapabilityResolver, CommercialCapabilityResolver>();

        // ── Typed Connector Adapter Pre-Call Gate Contracts (CN-C01) ─────────
        services.TryAddSingleton<ConnectorRefreshCoordinator>();
        services.TryAddScoped<IConnectionBindingResolver, FailClosedConnectionBindingResolver>();
        services.TryAddScoped<IConnectorCredentialVault, FailClosedConnectorCredentialVault>();
        services.TryAddScoped<IConnectorPreCallGate, ConnectorPreCallGate>();

        // ── Webhook UnitOfWork Fallback (fail-closed until Integrations overrides) ──
        services.TryAddScoped<IWebhookUnitOfWork, FailClosedWebhookUnitOfWork>();

        // ── Connection Lifecycle, Egress & Resilient Recovery (CN-C02) ───────
        services.TryAddSingleton<IOperationConnectionPinStore, InMemoryOperationConnectionPinStore>();
        services.TryAddSingleton<IConnectionQuarantineStore, InMemoryConnectionQuarantineStore>();
        services.TryAddScoped<IConnectionBindingCatalog, FailClosedConnectionBindingCatalog>();
        services.TryAddScoped<IDeterministicConnectionResolver, DeterministicConnectionResolver>();
        services.TryAddSingleton<IConnectionLifecycleCoordinator, ConnectionLifecycleCoordinator>();
        services.TryAddSingleton<IConnectorEgressPolicy, ConnectorEgressPolicy>();
        services.TryAddSingleton<IConnectorOperationJournal, InMemoryConnectorOperationJournal>();
        services.TryAddSingleton<IConnectorCircuitBreakerRegistry, InMemoryConnectorCircuitBreakerRegistry>();
        services.TryAddSingleton<IConnectorDelayProvider, SystemConnectorDelayProvider>();
        services.TryAddScoped<IConnectorResilientExecutor, ConnectorResilientExecutor>();

        // ── Memory Cache & Static Nav / Permission Catalogs ────────────────────
        services.AddMemoryCache();
        services.AddSingleton<
            IStaticNavigationCatalogInvalidator,
            StaticNavigationCatalogInvalidator
        >();
        services.AddSingleton<IPermissionCatalogCache, PermissionCatalogCache>();

        return services;
    }

    private static IEnumerable<Assembly> GetGeneratedApplicationAssemblies(
        IEnumerable<Type> handlerAssemblyMarkerTypes
    )
    {
        return handlerAssemblyMarkerTypes
            .Select(markerType => markerType.Assembly)
            .Distinct()
            .Where(assembly =>
            {
                var name = assembly.GetName().Name;
                return name?.EndsWith(".Application", StringComparison.Ordinal) == true;
            });
    }

    private static void RegisterActiveGeneratedMediatorRegistrations(
        IServiceCollection services,
        Assembly apiAssembly,
        IEnumerable<Type> activeMarkerTypes
    )
    {
        var registrationMethod = apiAssembly
            .GetType(
                "AstraFlow.Mediator.AstraFlowGeneratedMediatorRegistration",
                throwOnError: false
            )
            ?.GetMethod("AddAstraFlowGeneratedMediatorRegistrations", [typeof(IServiceCollection)]);

        if (registrationMethod is null)
        {
            throw new InvalidOperationException(
                $"AstraFlow.Generators did not emit mediator registrations for active API assembly '{apiAssembly.GetName().Name}'. "
                    + "Ensure the API project references AstraFlow.Generators as a private analyzer and rebuild it."
            );
        }

        // The API generator currently emits handlers from every referenced project. Build that
        // output once in isolation, then retain only concrete registrations owned by Core or
        // an active module marker. Fail closed if the generator ever emits a different shape.
        var generatedRegistrations = new ServiceCollection();
        registrationMethod.Invoke(null, [generatedRegistrations]);

        var activeAssemblies = activeMarkerTypes
            .Select(markerType => markerType.Assembly)
            .Append(typeof(ApplicationServiceExtensions).Assembly)
            .ToHashSet();
        var seenRegistrations = new HashSet<(Type Service, Type Implementation)>();

        foreach (var descriptor in generatedRegistrations)
        {
            if (descriptor.ImplementationType is not { } implementationType)
            {
                throw new InvalidOperationException(
                    "AstraFlow generated mediator registrations must use concrete ImplementationType descriptors. "
                        + $"Unsupported descriptor for '{descriptor.ServiceType.FullName}'."
                );
            }

            if (!seenRegistrations.Add((descriptor.ServiceType, implementationType)))
            {
                throw new InvalidOperationException(
                    "AstraFlow generated mediator output contains a duplicate registration for "
                        + $"'{descriptor.ServiceType.FullName}' implemented by '{implementationType.FullName}'."
                );
            }

            if (activeAssemblies.Contains(implementationType.Assembly))
                services.Add(descriptor);
        }
    }

    private static void InvokeGeneratedRegistration(
        IServiceCollection services,
        Assembly assembly,
        string registrationTypeName,
        string registrationMethodName,
        string registrationKind
    )
    {
        var registrationMethod = assembly
            .GetType(registrationTypeName, throwOnError: false)
            ?.GetMethod(registrationMethodName, [typeof(IServiceCollection)]);

        if (registrationMethod is null)
        {
            throw new InvalidOperationException(
                $"AstraFlow.Generators did not emit the required {registrationKind} registration "
                    + $"for active assembly '{assembly.GetName().Name}'. Ensure the project references "
                    + "AstraFlow.Generators as a private analyzer and rebuild it."
            );
        }

        registrationMethod.Invoke(null, [services]);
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
