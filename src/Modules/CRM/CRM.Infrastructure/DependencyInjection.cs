using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using CRM.Application;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.BackgroundJobs;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Persistence.Seeding;
using CRM.Infrastructure.Providers;
using CRM.Infrastructure.Reporting;
using CRM.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CRM.Infrastructure;

/// <summary>
/// CRM module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CRM module services
    /// </summary>
    public static IServiceCollection AddCRMModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (entity type catalog & existence checker)
        services.AddCRMApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            CRMDbContext,
            SqlServerCRMDbContext,
            OracleCRMDbContext,
            PostgreSqlCRMDbContext
        >(configuration, "CRM");

        // Register CRM context in the outbox processing registry
        services.AddOutboxProcessing<CRMDbContext>();

        // Register Repositories & UnitOfWork for CRM context
        services.AddScoped<ICrmLeadRepository, CrmLeadRepository>();
        services.AddScoped<ICrmOpportunityRepository, CrmOpportunityRepository>();
        services.AddScoped<ICrmAccountContactRefRepository, CrmAccountContactRefRepository>();
        services.AddScoped<ICrmPersonContactRefRepository, CrmPersonContactRefRepository>();
        services.AddScoped<ICrmPipelineRepository, CrmPipelineRepository>();
        services.AddScoped<
            ICrmContactOperationCorrelationRepository,
            CrmContactOperationCorrelationRepository
        >();
        services.AddScoped<ICrmSalesActivityRepository, CrmSalesActivityRepository>();
        services.AddScoped<ICrmSettingsRepository, CrmSettingsRepository>();
        services.AddScoped<ICrmPipelineAccessRepository, CrmPipelineAccessRepository>();
        services.AddScoped<ICrmRecordManagerGrantRepository, CrmRecordManagerGrantRepository>();
        services.AddScoped<ICrmApprovalDecisionRepository, CrmApprovalDecisionRepository>();
        services.AddScoped<ICRMUnitOfWork, CRMUnitOfWork>();

        // Register D4/B Record Visibility Policy and Idempotency Store
        services.AddScoped<ICrmRecordVisibilityPolicy, CrmRecordVisibilityPolicy>();
        services.AddScoped<ICrmPipelineTemplateProvider, CrmPipelineTemplateProvider>();
        services.AddScoped<ICrmSportsContract, CrmSportsContract>();
        services.AddScoped<ICrmIdempotencyStore, CrmIdempotencyStore>();
        services.AddScoped<
            Core.Application.Idempotency.IIdempotencyReceiptPurger,
            CrmIdempotencyReceiptPurger
        >();

        // Safe fallback for CRM Contact and Follow-up seam in isolated unit testing
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService,
            FallbackCrmContactService
        >(services);
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICrmContactDirectoryWriteFacade,
            FallbackCrmContactService
        >(services);
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICrmFollowUpTaskService,
            FallbackCrmFollowUpTaskService
        >(services);
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader,
            FallbackCrmTenantUserLookupReader
        >(services);
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader,
            FallbackCrmTenantTeamLookupReader
        >(services);
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<
            Core.Application.Abstractions.Crm.ICatalogQuoteLookupReader,
            FallbackCatalogQuoteLookupReader
        >(services);

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<CRMSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CRMSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new CRMModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, CRMModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, CRMDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // Exactly 32 permission definitions (27 HTTP + 5 polymorphic bridge; zero read_all)
        services.AddSingleton<IModulePermissionProvider, CRMPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, CRMMenuProvider>();

        // Register feature & quota definitions provider (auto-discovered by FeatureSeeder at startup)
        services.AddSingleton<IModuleFeatureProvider, CRMFeatureProvider>();

        // Register CRM Data Exchange providers & batch natural-key EntityLookupProvider
        services.AddScoped<IEntityLookupProvider, CrmEntityLookupProvider>();
        services.AddScoped<IEntityDataExchangeProvider, CrmLeadDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, CrmAccountDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, CrmContactDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, CrmOpportunityDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, CrmActivityDataExchangeProvider>();

        // Register CRM Executive Reporting dataset providers
        services.AddScoped<IReportDatasetProvider, CrmCommercialReportDatasetProvider>();

        return services;
    }
}
