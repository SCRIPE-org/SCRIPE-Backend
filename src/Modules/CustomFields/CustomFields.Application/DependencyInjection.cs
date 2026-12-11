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
        // on -- this app doesn't enable that today, so the bug would instead be
        // silent) or pins the FIRST-resolved request's localizer for the app's entire
        // lifetime, which for a multi-tenant/multi-locale app means error messages
        // could get stuck in the wrong language for every later request. Found by
        // Task 6's review, fixed here in Task 7 (Wave 2 Step 2.1) alongside this
        // file's own rewire onto the registry. TextValueTypeHandler picked up its own
        // ILocalizer dependency in the Wave 1 closure batch (the 4000-character guard
        // on Validate), so all five handlers now share the identical Scoped rationale.
        // SaveEntityCustomFieldValuesCommandHandler itself (and every other
        // AstraFlow.Mediator request handler) is registered Scoped by
        // AddAstraFlowMediator's assembly scan, so Scoped is also the correct
        // direction for a dependency it captures per request.
        services.AddScoped<IValueTypeHandlerRegistry, ValueTypeHandlerRegistry>();

        // Individual IValueTypeHandler registrations added by Tasks 2-6.
        // TextValueTypeHandler also gained an ILogger<TextValueTypeHandler>
        // constructor parameter in Wave 2 Step 2.5 Task 3 (R12), so fail-closed
        // ValidatorKind regex timeouts are observable (LogWarning). No
        // registration line changes for that: AddScoped resolves the
        // constructor's parameters from the container, and ASP.NET Core's
        // generic host registers the open ILogger<> generic itself -- see the
        // Scoped-lifetime note above (TRAP 13, Wave 2 Step 2.5 fact sheet): a
        // Scoped class depending on the framework's ILogger<T> is not a captive
        // dependency, since ILogger<T> outliving its Scoped consumer is the safe
        // direction, unlike the ILocalizer case this comment block exists for.
        services.AddScoped<IValueTypeHandler, TextValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, NumberValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, BooleanValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, DateValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, SelectValueTypeHandler>();
        // Wave 3.1 Task 5 (ruling R8). No new dependency shape: LongTextValueTypeHandler
        // needs only ILocalizer (no ILogger -- it has no regex to time out), so it
        // shares TextValueTypeHandler's Scoped rationale above without needing a
        // new registration line for anything else.
        services.AddScoped<IValueTypeHandler, LongTextValueTypeHandler>();
        // Wave 3.1 Task 7 (ruling R7). Also only ILocalizer -- zone validation goes
        // through Core.Application.Scheduling.TimeZoneContext.Create (a static
        // factory method, not an injected service), so no new dependency shape here
        // either.
        services.AddScoped<IValueTypeHandler, DateTimeValueTypeHandler>();
        // Wave 3.1 Task 8 (rulings R5, R9). Also only ILocalizer -- the shared
        // option-resolution helper (OptionResolution.cs) is a plain static class,
        // not an injected service, and this handler itself never touches the child
        // EntityFieldValueOption table (that write happens in
        // SaveEntityCustomFieldValuesCommandHandler's own option-write seam, R9.2).
        services.AddScoped<IValueTypeHandler, MultiSelectValueTypeHandler>();
        // Wave 3.2 Tier B Batch 1 (rulings R1, R3, R4). Only ILocalizer for all
        // three -- Email/Url/Phone validate via structural parsing (MailAddress,
        // Uri.TryCreate, hand-rolled E.164 grammar) with no additional injected
        // dependency, same Scoped rationale as every handler above.
        services.AddScoped<IValueTypeHandler, EmailValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, UrlValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, PhoneValueTypeHandler>();
        // Wave 3.2 Tier B Batch 2 (ruling R2, PD-2). Only ILocalizer for both --
        // Percent/Rating validate via a range check layered on the same
        // TryToDecimal parse NumberValueTypeHandler already uses (duplicated, not
        // shared -- see each handler's own doc comment), no additional injected
        // dependency, same Scoped rationale as every handler above.
        services.AddScoped<IValueTypeHandler, PercentValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, RatingValueTypeHandler>();
        // Wave 3.3 Backend Task A (rulings R1, R2). Only ILocalizer -- currency-code shape
        // validation is a hand-rolled bounded check (IsValidCurrencyCode), not an injected
        // service, same Scoped rationale as every handler above.
        services.AddScoped<IValueTypeHandler, CurrencyValueTypeHandler>();
        // Wave 3.3 Backend Task B (rulings R3, R4, R5). Only ILocalizer for all three --
        // Duration/Time/Color all validate via a hand-rolled bounded check
        // (TryToDecimal+range, TryParseCanonical, TryNormalize respectively), no
        // additional injected dependency, same Scoped rationale as every handler above.
        services.AddScoped<IValueTypeHandler, DurationValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, TimeValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, ColorValueTypeHandler>();
        // Wave 4. The FIRST handlers with dependencies beyond ILocalizer: IEntityTypeRegistry
        // (singleton, in-memory -- safe for a Scoped consumer to hold), IIdEncryptionService, and
        // IEntityReadAuthorizer, which is itself Scoped because it reads ICurrentUser and the
        // per-request DbContexts behind IEntityExistenceRegistry. Scoped is therefore not merely the
        // house default here but mandatory: a Singleton would capture one caller's identity and apply
        // their permissions to every later request's reference writes. UserReferenceValueTypeHandler
        // DERIVES from EntityReferenceValueTypeHandler, so both lines resolve the same four
        // constructor parameters; the registry keys them apart by their own Type property, which the
        // derived class overrides.
        services.AddScoped<IValueTypeHandler, EntityReferenceValueTypeHandler>();
        services.AddScoped<IValueTypeHandler, UserReferenceValueTypeHandler>();
        // Wave 3.4. File and Image DERIVE from EntityReferenceValueTypeHandler, so they inherit the
        // whole Scoped rationale above verbatim -- IEntityReadAuthorizer is per-request, and a
        // Singleton here would apply one caller's permissions to every later reference write -- plus
        // one reason of their own: they add IMediaFileOwnershipReader, registered Scoped by
        // Media.Infrastructure because it reads through the per-request MediaDbContext and its answer
        // depends on that context's ambient tenant filter. Capturing either dependency beyond a
        // request would defeat the owner-pair fence these two types exist to apply. RichText has no
        // dependency beyond ILocalizer (the sanitizer is a static class) and so shares
        // LongTextValueTypeHandler's rationale instead. All five constructor parameters resolve for
        // both media lines; the registry keys the two apart by their own Type property.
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

        // Wave 5 row 5.3 visibility rules. SINGLETON, and deliberately so -- the contrast with
        // the restriction resolver directly above is the point. That one must be Scoped because it
        // reads ICurrentUser; this one has no dependencies at all and MUST NOT acquire any, because
        // a Context rule's outcome must not vary with the caller (ruling R1: per-caller hiding is
        // field-level security's job). Registering it Singleton makes that a structural fact rather
        // than a convention -- a future edit that injects ICurrentUser here becomes a captive
        // dependency that fails at startup instead of quietly leaking a caller-dependent answer.
        services.AddSingleton<IFieldVisibilityEvaluator, FieldVisibilityEvaluator>();

        // Scoped, unlike the evaluator above: it holds repositories, which hold the
        // per-request DbContext. The two are separated on purpose -- the evaluator stays
        // dependency-free so its answer cannot vary with the caller (ruling R1), while all the
        // I/O lives here.
        services.AddScoped<IFieldVisibilityRuleLoader, FieldVisibilityRuleLoader>();
        services.AddScoped<IFieldVisibilityRuleValidator, FieldVisibilityRuleValidator>();

        // Wave 6 row 6.3. Scoped, necessarily: it holds two repositories, which hold the per-request
        // DbContext. Shared between the usage query and the delete gate so the number an admin was
        // shown before confirming is the number the server refuses on -- two count implementations
        // would eventually disagree, and the refusal message would then describe data neither table
        // holds.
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
