using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PartyKernel.Application;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Infrastructure.BackgroundJobs;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence.Repositories;
using PartyKernel.Infrastructure.Persistence.Seeding;
using PartyKernel.Infrastructure.Providers;
using PartyKernel.Infrastructure.Services;

namespace PartyKernel.Infrastructure;

/// <summary>
/// PartyKernel module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add PartyKernel module services
    /// </summary>
    public static IServiceCollection AddPartyKernelModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddPartyKernelApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            PartyKernelDbContext,
            SqlServerPartyKernelDbContext,
            OraclePartyKernelDbContext,
            PostgreSqlPartyKernelDbContext
        >(configuration, "PartyKernel");

        // Register PartyKernel context in the outbox processing registry
        services.AddOutboxProcessing<PartyKernelDbContext>();

        // Register PartyKernel context for durable idempotency receipts
        services.AddModuleReceiptContext<PartyKernelDbContext>("PartyKernel");

        // Register UnitOfWork for PartyKernel context
        services.AddScoped<IPartyKernelUnitOfWork, PartyKernelUnitOfWork>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<PartyKernelSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<PartyKernelSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new PartyKernelModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, PartyKernelModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, PartyKernelDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, PartyKernelPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, PartyKernelMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, PartyKernelFeatureProvider>();

        services.AddScoped<IPartyRepository, PartyRepository>();
        services.AddScoped<IPartyTenantUsageStore, PartyTenantUsageStore>();
        services.AddScoped<IPartyIdentityAuditReader, PartyIdentityAuditReader>();
        services.AddScoped<IPartyContactLookupReader, PartyContactLookupReader>();
        services.AddScoped<IPartyEntityLookupReader, PartyEntityLookupReader>();

        // Cross-module read contract (D-12/D-25): mandatory, no permissive no-op default.
        services.AddScoped<IPartyReader, PartyReader>();
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<
                IPersonnelDirectorySource,
                PartyKernelPersonnelDirectoryReader
            >()
        );
        services.AddScoped<IPartyKernelContract, PartyKernelContract>();
        services.AddScoped<IPartyPersonRepository, PartyPersonRepository>();
        services.AddScoped<
            IPartyPersonCreateReceiptRepository,
            PartyPersonCreateReceiptRepository
        >();
        services.AddScoped<
            IPartyOrganizationCreateReceiptRepository,
            PartyOrganizationCreateReceiptRepository
        >();
        services.AddScoped<
            IContactPointCreateReceiptRepository,
            ContactPointCreateReceiptRepository
        >();
        services.AddScoped<IPartyOrganizationRepository, PartyOrganizationRepository>();
        services.AddScoped<IPartyRoleRepository, PartyRoleRepository>();
        services.AddScoped<IContactPointRepository, ContactPointRepository>();
        services.AddScoped<IPartyRelationshipRepository, PartyRelationshipRepository>();
        services.AddScoped<IMergeCandidateRepository, MergeCandidateRepository>();

        // CRM Party Seam (SCRIPE-732)
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmPartyReadService,
            CrmPartyReadService
        >();
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmPartyWriteFacade,
            CrmPartyWriteFacade
        >();

        // SCRIPE Data Exchange Studio providers
        services.AddScoped<
            Core.Application.DataExchange.IEntityDataExchangeProvider,
            DataExchange.PartyPersonDataExchangeProvider
        >();
        services.AddScoped<
            Core.Application.DataExchange.IEntityDataExchangeProvider,
            DataExchange.PartyOrganizationDataExchangeProvider
        >();
        services.AddScoped<
            Core.Application.DataExchange.IEntityDataExchangeProvider,
            DataExchange.PartyContactPointDataExchangeProvider
        >();

        return services;
    }
}

/// <summary>
/// PartyKernel module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class PartyKernelModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("PartyKernel", "/api/v1/party-kernel", "1.0");
    }
}
