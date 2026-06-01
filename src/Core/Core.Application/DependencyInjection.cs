using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Diagnostics;
using Core.Application.Security;
using Core.Application.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application;

/// <summary>
/// Extension methods for registering Core.Application services.
/// All mediator, mapping, and diagnostics use native AstraFlow 1.3.0 APIs directly.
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
        // ── AstraFlow Mapping options ──────────────────────────────────────────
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

        // ── AstraFlow Mediator ─────────────────────────────────────────────────
        var allAssemblyMarkerTypes = new List<Type>(handlerAssemblyMarkerTypes) { typeof(ApplicationServiceExtensions) };
        services.AddAstraFlowMediator(
            validateRequestCoverage: true,
            assemblyMarkerTypes: allAssemblyMarkerTypes.ToArray());

        // ── Pipeline Behaviors (order is security-critical) ────────────────────
        // Registration order = pre-handler execution order.
        // Post-handler unwinds in reverse. DO NOT reorder without security review.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(FeatureCheckBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(WebhookDispatchBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CachingBehavior<,>));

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
        services.AddAstraFlowMapper(handlerAssemblyMarkerTypes);

        // ── AstraFlow Diagnostics ──────────────────────────────────────────────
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
