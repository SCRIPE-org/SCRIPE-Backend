using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using CustomFields.Application;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.BackgroundJobs;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using CustomFields.Infrastructure.Persistence.Seeding;
using CustomFields.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Infrastructure;

/// <summary>
/// CustomFields module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CustomFields module services
    /// </summary>
    public static IServiceCollection AddCustomFieldsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddCustomFieldsApplication();

        // Wave 1 Step 1.4: config-driven kill switch for the read-cutover flag
        // mechanism (see CustomFieldsCutoverOptions doc comment) -- independent of
        // IFeatureChecker's own fail-open behavior. Defaults to Enabled = false when
        // the section is absent, since Configure<T> binds against an empty
        // configuration section by leaving POCO defaults untouched.
        services.Configure<CustomFieldsCutoverOptions>(
            configuration.GetSection("CustomFields:Cutover")
        );

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            CustomFieldsDbContext,
            SqlServerCustomFieldsDbContext,
            OracleCustomFieldsDbContext,
            PostgreSqlCustomFieldsDbContext
        >(configuration, "CustomFields");

        // Register CustomFields context in the outbox processing registry
        services.AddOutboxProcessing<CustomFieldsDbContext>();

        // Register CustomFields context for durable idempotency receipts
        services.AddModuleReceiptContext<CustomFieldsDbContext>("CustomFields");

        // Register UnitOfWork for CustomFields context
        services.AddScoped<ICustomFieldsUnitOfWork, CustomFieldsUnitOfWork>();

        // Register repositories
        services.AddScoped<ICustomFieldRepository, CustomFieldRepository>();
        services.AddScoped<ICustomFieldValueRepository, CustomFieldValueRepository>();
        services.AddScoped<IEntityFieldValueRepository, EntityFieldValueRepository>();
        services.AddScoped<IFieldDefinitionRepository, FieldDefinitionRepository>();
        services.AddScoped<IFieldVersionRepository, FieldVersionRepository>();
        services.AddScoped<IFieldOptionRepository, FieldOptionRepository>();
        services.AddScoped<IFieldValueSnapshotRepository, FieldValueSnapshotRepository>();
        // Wave 5 row 5.2: FieldGroup's first read/write path.
        services.AddScoped<IFieldGroupRepository, FieldGroupRepository>();
        services.AddScoped<IFieldVisibilityRuleRepository, FieldVisibilityRuleRepository>();
        // Wave 3.1 Task 8: the MultiSelect child table's first reader/writer.
        services.AddScoped<IEntityFieldValueOptionRepository, EntityFieldValueOptionRepository>();

        // P-4 shared option sets. Three repositories for the three entities; the version one also
        // carries the cross-tenant "is anything still bound to this set" count the delete path
        // refuses on.
        services.AddScoped<IOptionSetRepository, OptionSetRepository>();
        services.AddScoped<IOptionSetVersionRepository, OptionSetVersionRepository>();
        services.AddScoped<IOptionSetItemRepository, OptionSetItemRepository>();

        // Enterprise envelope encryption & key lifecycle repositories
        services.AddScoped<ITenantEncryptionKeyRepository, TenantEncryptionKeyRepository>();
        services.AddScoped<IMigrationSessionRepository, MigrationSessionRepository>();
        services.AddScoped<IEncryptionAuditLogRepository, EncryptionAuditLogRepository>();

        // Register pure field mapping builder.
        // Scoped (not Singleton): Wave 2 Step 2.1 Task 9 injects
        // IValueTypeHandlerRegistry into this class (registry-driven
        // Options-ownership check, replacing a hardcoded
        // `== CustomFieldValueType.Select` comparison). That registry is
        // itself AddScoped (Task 7 fixed a captive-dependency bug: it
        // depends on AddScoped ILocalizer through its handlers) -- leaving
        // THIS registration as Singleton would recapture the same scoped
        // dependency into a singleton and reintroduce the exact bug Task 7
        // just fixed. Verified safe: this class's only 2 callers
        // (CreateCustomFieldCommandHandler, BackfillFieldDefinitionsCommandHandler)
        // are themselves ordinary AstraFlow.Mediator request handlers,
        // registered Scoped by the mediator's own assembly scan -- never
        // Singleton, so Scoped here introduces no NEW captive dependency.
        services.AddScoped<IFieldDefinitionBundleBuilder, FieldDefinitionBundleBuilder>();

        // P-4. Scoped, necessarily: it holds four repositories, which hold the per-request DbContext.
        // Not an IRequestHandler, so the mediator's assembly scan does not find it -- the bind and
        // rebind handlers both take it as a dependency and would fail to resolve without this line.
        services.AddScoped<CustomFields.Application.OptionSets.OptionSetBindingApplier>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<CustomFieldsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CustomFieldsSoftDeleteCleanupJob>()
        );

        // Register tenant key rewrap background job for zero-downtime ciphertext migrations
        services.AddScoped<TenantKeyRewrapJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<TenantKeyRewrapJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new CustomFieldsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, CustomFieldsModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, CustomFieldsDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, CustomFieldsPermissionProvider>();
        // P-4. A SECOND provider for the same module, not an edit of the one above: PermissionSeeder
        // flattens every registered IModulePermissionProvider and keys on Resource+Action, so two
        // providers per module are legal and keep the option-set permissions in a file of their own.
        services.AddSingleton<IModulePermissionProvider, CustomFieldOptionSetsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, CustomFieldsMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, CustomFieldsFeatureProvider>();

        // Wave 6 row 6.4. Scoped rather than Singleton only for consistency with its neighbours --
        // the writer is stateless and holds no dependencies. It lives in Infrastructure because
        // ClosedXML is an infrastructure concern; the Application layer sees only the interface.
        services.AddScoped<
            CustomFields.Application.Abstractions.ICustomFieldDefinitionExportService,
            Services.CustomFieldDefinitionExportService
        >();

        // Wave 6 row 6.4's completion: the VALUE export's own writer, sibling of the one above and
        // registered the same way for the same reason (stateless, ClosedXML is infrastructure).
        // A separate registration for a separate interface -- see CustomFieldValueExportService's own
        // doc comment for why this is not an overload folded into the definitions writer.
        services.AddScoped<
            CustomFields.Application.Abstractions.ICustomFieldValueExportService,
            Services.CustomFieldValueExportService
        >();

        // Wave 4 row 4.5. The write half of the EntityReference/UserReference lifecycle: clears a
        // reference whose target row was deleted. Scoped, because it writes through the module's
        // request-scoped DbContext -- which is also the scope OutboxProcessorJob creates per batch,
        // so EntityDeletedEventHandler resolves it correctly when driven from the outbox.
        services.AddScoped<
            CustomFields.Application.Abstractions.IEntityReferenceCleanupService,
            Services.EntityReferenceCleanupService
        >();

        // Authenticated AES-256-GCM encryption at rest for sensitive/restricted custom fields.
        services.AddSingleton<
            CustomFields.Application.Abstractions.IKeyManagementProvider,
            Providers.LocalKeyManagementProvider
        >();
        services.AddSingleton<
            CustomFields.Application.Abstractions.IFieldEncryptionService,
            Services.FieldEncryptionService
        >();

        // Finding F-5: CustomFields registered NO DSR participant, so a data-subject access request
        // returned nothing from custom fields and an erasure request left every value row intact --
        // while the DSR machinery reported success. DsrModuleExecution is keyed by module name, so
        // adding a participant is idempotent per module and needs no change to the orchestrator.
        services.AddScoped<
            Core.Application.Abstractions.Compliance.IUserDataProvider,
            Compliance.CustomFieldsUserDataProvider
        >();
        services.AddScoped<
            Core.Application.Abstractions.Compliance.IUserDataAnonymizer,
            Compliance.CustomFieldsUserDataAnonymizer
        >();

        services.AddScoped<
            Core.Application.DataExchange.ICustomFieldBatchDataExchangeBridge,
            Services.CustomFieldBatchDataExchangeBridge
        >();

        return services;
    }
}

/// <summary>
/// CustomFields module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class CustomFieldsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("CustomFields", "/api/v1/custom-fields", "1.0");
    }
}
