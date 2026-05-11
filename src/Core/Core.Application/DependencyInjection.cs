using Core.Application.Abstractions;
using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Application.Diagnostics;
using Core.Application.Security;
using Core.Application.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application;

/// <summary>
/// Extension methods for registering Core.Application services
/// </summary>
public static class ApplicationServiceExtensions
{
    /// <summary>
    /// Add Core Application services to the DI container
    /// </summary>
    public static IServiceCollection AddCoreApplication(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        params Type[] handlerAssemblyMarkerTypes
    )
    {
        if (configuration is not null)
        {
            services.Configure<NexoraMediatorOptions>(
                configuration.GetSection(NexoraMediatorOptions.SectionName));
            services.Configure<MappingOptions>(
                configuration.GetSection(MappingOptions.SectionName));
            services.Configure<NexoraAstraFlowDiagnosticsOptions>(
                configuration.GetSection(NexoraAstraFlowDiagnosticsOptions.SectionName));
        }
        else
        {
            services.AddOptions<NexoraMediatorOptions>();
            services.AddOptions<MappingOptions>();
            services.AddOptions<NexoraAstraFlowDiagnosticsOptions>();
        }

        var mediatorOptions = configuration?
            .GetSection(NexoraMediatorOptions.SectionName)
            .Get<NexoraMediatorOptions>() ?? new NexoraMediatorOptions();

        // Register AstraFlow mediator with specified assemblies and configurable startup coverage validation.
        var allAssemblyMarkerTypes = new List<Type>(handlerAssemblyMarkerTypes) { typeof(ApplicationServiceExtensions) };
        services.AddAstraFlowMediator(
            validateRequestCoverage: mediatorOptions.ValidateRequestHandlerCoverage,
            assemblyMarkerTypes: allAssemblyMarkerTypes.ToArray());

        services.AddConfiguredNexoraPipelineBehaviors(mediatorOptions);
        // AuditBehavior removed - AuditableEntityInterceptor is the single source of truth

        // Register validators from all specified assemblies
        services.AddValidatorsFromAssemblyContaining(typeof(ApplicationServiceExtensions));
        foreach (var markerType in handlerAssemblyMarkerTypes)
        {
            services.AddValidatorsFromAssemblyContaining(markerType);
        }

        // Register DateTimeProvider
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // Register AstraFlow object mapping facade and the NEXORA secure ID adapter.
        services.AddScoped<ISecureIdCodec, NexoraSecureIdCodec>();
        services.AddAstraFlowMapper(handlerAssemblyMarkerTypes);

        // Register AstraFlow diagnostics — reports handlers, behaviors, mapping rules, and findings at startup.
        // Governed by the AstraFlow:Diagnostics section in appsettings.json.
        var diagnosticsOptions = configuration
            ?.GetSection(NexoraAstraFlowDiagnosticsOptions.SectionName)
            .Get<NexoraAstraFlowDiagnosticsOptions>() ?? new NexoraAstraFlowDiagnosticsOptions();

        services.AddAstraFlowDiagnostics(opts =>
        {
            opts.ValidateRequestCoverage  = diagnosticsOptions.ValidateRequestCoverage;
            opts.ValidateMappingCatalog   = diagnosticsOptions.ValidateMappingCatalog;
            opts.IncludeInfoFindings      = diagnosticsOptions.IncludeInfoFindings;

            // Ensure all handler assemblies are visible to the diagnostics scanner.
            opts.AssemblyMarkerTypes.Add(typeof(ApplicationServiceExtensions));
            foreach (var markerType in handlerAssemblyMarkerTypes)
                opts.AssemblyMarkerTypes.Add(markerType);
        });

        // Register Webhook Event Registry (singleton — populated by IWebhookEventCatalog implementations)
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();

        // Register Core webhook event catalog (auto-discovered post-build alongside module catalogs)
        services.AddSingleton<IWebhookEventCatalog, CoreWebhookEventCatalog>();

        // Register Domain Event Publisher
        services.AddScoped<Events.IDomainEventPublisher, Events.NexoraDomainEventPublisher>();

        // Register Memory Cache (used by MemoryCacheService fallback)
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
