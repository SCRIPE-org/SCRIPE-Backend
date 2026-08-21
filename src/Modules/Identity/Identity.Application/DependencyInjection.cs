using System.Reflection;
using Core.Application.Abstractions;
using Identity.Application.Projections;
using Identity.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Application;

/// <summary>
/// Identity Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Identity Application services (for mediator assembly scanning)
    /// </summary>
    public static IServiceCollection AddIdentityApplication(
        this IServiceCollection services)
    {
        // Register role audit service
        services.AddScoped<IRoleAuditService, RoleAuditService>();
        // NOTE: IdentityMappingRule is auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register it manually here — that causes a duplicate-pair startup error.

        // Register webhook event catalog (auto-discovered post-build via IWebhookEventCatalog)
        services.AddSingleton<IWebhookEventCatalog, IdentityWebhookEventCatalog>();

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, IdentityEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, IdentityEntityExistenceChecker>();
        // Wave 4: makes identity.user selectable from another module's picker, and resolvable by id
        // so a stored UserReference can render a name. Scoped, same as the existence checker directly
        // above and for the same reason -- it holds a repository, which holds the per-request
        // DbContext. See IdentityUserLookupProvider for why identity.admin/theme/user-group are
        // deliberately NOT handled.
        services.AddScoped<IEntityLookupProvider, IdentityUserLookupProvider>();

        // ── Tier 1 field-level security (cross-module, R6) ──────────────────────
        services.AddScoped<IFieldRestrictionQuery, FieldRestrictionQueryService>();

        // ── AstraFlow Projections ──────────────────────────────────────────────
        // Registered as scoped so they can be injected into query handlers.
        services.AddScoped<PermissionListProjection>();

        return services;
    }

    /// <summary>
    /// Get assembly for mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
