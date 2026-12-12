using System.Reflection;
using Core.Application.Abstractions;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Policies;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Application;

/// <summary>
/// CustomFields Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CustomFields Application services.
    /// </summary>
    public static IServiceCollection AddCustomFieldsApplication(this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Scoped (not Singleton): all 5 of these handlers inject ILocalizer, which is
        // registered AddScoped by LocalizationServiceCollectionExtensions
        // (Core.Infrastructure). Registering the registry/handlers as Singleton would
        // be a captive-dependency bug -- a singleton capturing a scoped ILocalizer
        // either fails container validation (when ValidateOnBuild/ValidateScopes is
        // on -- this app doesn't enable that today) or pins the FIRST-resolved request's localizer.
        // Both handlers and registry are registered Scoped so per-request ILocalizer instances
        // are never captured across requests.
        // SaveEntityCustomFieldValuesCommandHandler itself (and every other
        // AstraFlow.Mediator request handler) is registered Scoped by
        // AddAstraFlowMediator's assembly scan, so Scoped is also the correct
        // direction for a dependency it captures per request.
        services.AddScoped<IValueTypeHandlerRegistry, ValueTypeHandlerRegistry>();

        // Individual IValueTypeHandler registrations (TextValueTypeHandler also injects
        // ILogger<TextValueTypeHandler> for bounded regex-timeout diagnostics).
        services.AddScoped<IValueTypeHandler, TextValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, NumberValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, BooleanValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, DateValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, SelectValueTypeHandler>();
        // LongText, DateTime, and MultiSelect value-type handlers.
        services.AddScoped<IValueTypeHandler, LongTextValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, DateTimeValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, MultiSelectValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, EmailValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, UrlValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, PhoneValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, PercentValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, RatingValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, CurrencyValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, DurationValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, TimeValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, ColorValueTypeHandler>();
        // Reference handlers injecting IEntityTypeRegistry, IIdEncryptionService, and IEntityReadAuthorizer.
        services.AddScoped<IValueTypeHandler, EntityReferenceValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, UserReferenceValueTypeHandler>();
        // File/Image handlers add IMediaFileOwnershipReader for the owner-pair fence; RichText uses ILocalizer.
        services.AddScoped<IValueTypeHandler, FileValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, ImageValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, RichTextValueTypeHandler>();

        // Tier 1 field-level security (pre-plan ruling R1). Scoped, and necessarily so:
        // it reads ICurrentUser, which is per-request by definition. A Singleton here
        // would pin the first caller's restricted-field set for the process lifetime --
        // that is not a captive-dependency nuisance like the ILocalizer case above, it is
        // one admin's field restrictions silently applied to every other admin.
        services.AddScoped<ICustomFieldRestrictionResolver, CustomFieldRestrictionResolver>();
        services.AddScoped<
            ICustomFieldRequiredFieldsQuery,
            CustomFieldRequiredFieldsQueryService
        >();
        services.AddScoped<ISetupAccountCustomFieldService, SetupAccountCustomFieldService>();
        services.AddScoped<ITenantCryptographicProvisioner, TenantCryptographicProvisioner>();
        services.AddScoped<ICustomFieldScopePolicy, CustomFieldScopePolicy>();

        // Visibility rule evaluator — stateless Singleton so results never vary by caller.
        services.AddSingleton<IFieldVisibilityEvaluator, FieldVisibilityEvaluator>();

        // Visibility rule loader and validator.
        services.AddScoped<IFieldVisibilityRuleLoader, FieldVisibilityRuleLoader>();
        services.AddScoped<IFieldVisibilityRuleValidator, FieldVisibilityRuleValidator>();

        // Usage probe shared between the usage query and delete gate.
        services.AddScoped<IFieldUsageProbe, FieldUsageProbe>();

        services.AddScoped<
            ICustomFieldDefinitionsReportDatasetBuilder,
            ExportCustomFieldDefinitionsQueryHandler
        >();
        services.AddScoped<
            ICustomFieldValuesReportDatasetBuilder,
            ExportCustomFieldValuesQueryHandler
        >();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
