using System.Reflection;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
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
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        // Register role audit service
        services.AddScoped<IRoleAuditService, RoleAuditService>();
        services.AddScoped<LandingTargetValidator>();
        services.AddScoped<AdminLandingResolutionService>();
        services.AddScoped<IWorkspaceEntryDiagnosticsService, WorkspaceEntryDiagnosticsService>();
        services.AddScoped<
            Identity.Application.Queries.Menu.IMenuAccessEvaluator,
            Identity.Application.Queries.Menu.MenuAccessEvaluator
        >();
        services.AddScoped<
            Identity.Application.Queries.Menu.IMenuAccessEvaluationService,
            Identity.Application.Queries.Menu.MenuAccessEvaluationService
        >();
        services.AddScoped<
            ICachePostProcessor<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>,
            NavigationRedirectPostProcessor
        >();
        services.AddScoped<
            Identity.Application.Behaviors.ISovereignAccountSecurityEvaluator,
            Identity.Application.Behaviors.SovereignAccountSecurityEvaluator
        >();
        services.AddScoped<
            Identity.Application.Abstractions.IAccountPrincipalContextResolver,
            Identity.Application.Services.AccountPrincipalContextResolver
        >();
        services.AddTransient(
            typeof(AstraFlow.Mediator.IPipelineBehavior<,>),
            typeof(Identity.Application.Behaviors.SovereignAccountSecurityBehavior<,>)
        );
        services.AddTransient(
            typeof(AstraFlow.Mediator.IPipelineBehavior<,>),
            typeof(Identity.Application.Behaviors.PreAuthRlsElevationBehavior<,>)
        );

        // Register account setup & activation service (cooldown, rate limiting, token dispatch)
        services.AddScoped<IAccountSetupService, AccountSetupService>();
        // NOTE: IdentityMappingRule is auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register it manually here — that causes a duplicate-pair startup error.

        // Register webhook event catalog (auto-discovered post-build via IWebhookEventCatalog)
        services.AddSingleton<IWebhookEventCatalog, IdentityWebhookEventCatalog>();

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, IdentityEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, IdentityEntityExistenceChecker>();
        // Makes identity.customer-account selectable from another module's picker, and resolvable by id
        // so a stored UserReference can render a name. Scoped, same as the existence checker directly
        // above and for the same reason -- it holds a repository, which holds the per-request
        // DbContext. See IdentityCustomerAccountLookupProvider for why identity.theme and identity.user-group are
        // deliberately NOT handled.
        services.AddScoped<IEntityLookupProvider, IdentityCustomerAccountLookupProvider>();
        // Provides entity lookup for identity.admin, as a dedicated provider rather than a second key on the
        // user provider above -- Admin's TenantId is nullable where User's is not, its paged repository call
        // deliberately ignores the ambient tenant filter where the user one does not, and the two
        // projections derive IsActive from different columns. Both are registered against the same
        // service type; EntityLookupRegistry resolves whichever declares the requested key.
        services.AddScoped<IEntityLookupProvider, IdentityAdminLookupProvider>();

        // ── Tier 1 field-level security (cross-module, R6) ──────────────────────
        services.AddScoped<IFieldRestrictionQuery, FieldRestrictionQueryService>();

        return services;
    }

    /// <summary>
    /// Get assembly for mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
