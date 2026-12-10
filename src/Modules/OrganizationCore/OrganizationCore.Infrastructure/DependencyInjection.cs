using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrganizationCore.Application;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.BackgroundJobs;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using OrganizationCore.Infrastructure.Persistence.Seeding;
using OrganizationCore.Infrastructure.Providers;
using OrganizationCore.Infrastructure.Services;

namespace OrganizationCore.Infrastructure;

/// <summary>
/// OrganizationCore module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add OrganizationCore module services
    /// </summary>
    public static IServiceCollection AddOrganizationCoreModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddOrganizationCoreApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            OrganizationCoreDbContext,
            SqlServerOrganizationCoreDbContext,
            OracleOrganizationCoreDbContext,
            PostgreSqlOrganizationCoreDbContext
        >(configuration, "OrganizationCore");

        // Register OrganizationCore context in the outbox processing registry
        services.AddOutboxProcessing<OrganizationCoreDbContext>();

        // Register OrganizationCore context for durable idempotency receipts
        services.AddModuleReceiptContext<OrganizationCoreDbContext>("OrganizationCore");

        // Register UnitOfWork for OrganizationCore context
        services.AddScoped<IOrganizationCoreUnitOfWork, OrganizationCoreUnitOfWork>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<OrganizationCoreSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<OrganizationCoreSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new OrganizationCoreModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, OrganizationCoreModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, OrganizationCoreDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, OrganizationCorePermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, OrganizationCoreMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, OrganizationCoreFeatureProvider>();

        services.AddScoped<ILegalEntityRepository, LegalEntityRepository>();
        services.AddScoped<IBusinessUnitRepository, BusinessUnitRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<ISiteRepository, SiteRepository>();

        // Cross-module read contract (D-12/D-25): mandatory, no permissive no-op default.
        services.AddScoped<ISiteReader, SiteReader>();
        services.AddScoped<IBranchReader, BranchReader>();
        services.AddScoped<IDepartmentReader, DepartmentReader>();
        services.AddScoped<IBranchOperationsReader, BranchOperationsReader>();
        services.AddScoped<
            IOperationalScopeTargetOwnershipVerifier,
            SiteOperationalScopeOwnershipVerifier
        >();
        services.AddScoped<
            IOperationalScopeTargetOwnershipVerifier,
            OrganizationBranchOwnershipVerifier
        >();
        services.AddScoped<
            IOperationalScopeTargetOwnershipVerifier,
            DepartmentOperationalScopeOwnershipVerifier
        >();
        services.AddScoped<ITeamMembershipReader, TeamMembershipReader>();
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader,
            Services.CrmTenantTeamLookupReader
        >();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ITeamMembershipRepository, TeamMembershipRepository>();

        return services;
    }
}

/// <summary>
/// OrganizationCore module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class OrganizationCoreModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("OrganizationCore", "/api/v1/organization-core", "1.0");
    }
}
