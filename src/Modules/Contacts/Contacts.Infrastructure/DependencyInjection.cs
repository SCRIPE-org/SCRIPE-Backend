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
using Contacts.Application;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Contacts.Infrastructure.BackgroundJobs;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Persistence.Repositories;
using Contacts.Infrastructure.Persistence.Seeding;
using Contacts.Infrastructure.Providers;
using Contacts.Infrastructure.Services;

namespace Contacts.Infrastructure;

/// <summary>
/// Contacts module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Contacts module services
    /// </summary>
    public static IServiceCollection AddContactsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddContactsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            ContactsDbContext,
            SqlServerContactsDbContext,
            OracleContactsDbContext,
            PostgreSqlContactsDbContext
        >(configuration, "Contacts");

        // Register Contacts context in the outbox processing registry
        services.AddOutboxProcessing<ContactsDbContext>();

        // Register Contacts context for durable idempotency receipts
        services.AddModuleReceiptContext<ContactsDbContext>("Contacts");

        // Register UnitOfWork for Contacts context
        services.AddScoped<IContactsUnitOfWork, ContactsUnitOfWork>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<ContactsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<ContactsSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new ContactsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, ContactsModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, ContactsDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, ContactsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, ContactsMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, ContactsFeatureProvider>();

        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IPartyTenantUsageStore, PartyTenantUsageStore>();
        services.AddScoped<IPartyIdentityAuditReader, PartyIdentityAuditReader>();
        services.AddScoped<IPartyContactLookupReader, PartyContactLookupReader>();
        services.AddScoped<IPartyEntityLookupReader, PartyEntityLookupReader>();

        // Cross-module read contract (D-12/D-25): mandatory, no permissive no-op default.
        services.AddScoped<IContactReader, ContactReader>();
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<
                IPersonnelDirectorySource,
                ContactsPersonnelDirectoryReader
            >()
        );
        services.AddScoped<IContactsContract, ContactsContract>();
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

        // CRM Contact Seam (SCRIPE-732)
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService,
            CrmContactDirectoryReadService
        >();
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmContactDirectoryWriteFacade,
            CrmContactDirectoryWriteFacade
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
/// Contacts module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class ContactsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Contacts", "/api/v1/contacts", "1.0");
    }
}
