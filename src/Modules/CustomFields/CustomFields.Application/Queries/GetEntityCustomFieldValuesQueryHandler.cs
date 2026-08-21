using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for GetEntityCustomFieldValuesQuery. Runs the three security gates in
/// order: entity type is registered, caller holds the owner resource's view
/// permission, and (when an owner id is supplied) the record exists in the
/// caller's tenant.
/// </summary>
public sealed class GetEntityCustomFieldValuesQueryHandler
    : IRequestHandler<GetEntityCustomFieldValuesQuery, Result<IReadOnlyList<EntityCustomFieldValueResponse>>>
{
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOptions<CustomFieldsCutoverOptions> _cutoverOptions;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly IFieldVisibilityRuleLoader _visibilityRules;
    private readonly IFieldVisibilityEvaluator _visibility;

    public GetEntityCustomFieldValuesQueryHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityFieldValueRepository entityFieldValues,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IOptions<CustomFieldsCutoverOptions> cutoverOptions,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        IValueTypeHandlerRegistry registry,
        ICustomFieldRestrictionResolver restrictions,
        IFieldVisibilityRuleLoader visibilityRules,
        IFieldVisibilityEvaluator visibility)
    {
        _definitions = definitions;
        _values = values;
        _entityFieldValues = entityFieldValues;
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _featureChecker = featureChecker;
        _cutoverOptions = cutoverOptions;
        _featureProviders = featureProviders;
        _registry = registry;
        _restrictions = restrictions;
        _visibilityRules = visibilityRules;
        _visibility = visibility;
    }

    /// <summary>
    /// Wave 1 Step 1.4 final-review Fix 2: a code-level allow-list check that is
    /// independent of IFeatureChecker entirely, using the SAME source of truth that
    /// registers cutover flags in the first place (each module's own
    /// IModuleFeatureProvider.GetFeatures(), e.g. CustomFieldsFeatureProvider).
    /// IFeatureChecker fails OPEN in two of this codebase's three implementations
    /// (NoOpFeatureChecker always, HttpFeatureChecker on any error) -- if the
    /// per-tenant flag check were the only gate left once the environment-wide kill
    /// switch is enabled, an Entitlements outage would cut over every entity type for
    /// every tenant, not just the intended canary. This check can never fail open: an
    /// entity type whose flag was never registered in code has no matching
    /// FeatureDefinition here regardless of what any IFeatureChecker implementation
    /// would say about it.
    /// </summary>
    private bool IsEntityTypeRegisteredForCutover(string entityTypeKey) =>
        _featureProviders
            .SelectMany(p => p.GetFeatures())
            .Any(f => f.Key == CustomFieldsCutoverFlags.FlagNameFor(entityTypeKey));

    public async Task<Result<IReadOnlyList<EntityCustomFieldValueResponse>>> Handle(
        GetEntityCustomFieldValuesQuery request,
        CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        Guid? ownerId = null;
        if (request.OwnerId is not null)
        {
            var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["customFields.values.invalidOwnerId"]);
            }

            var tenantId = _currentUser.EffectiveTenantId;
            var exists = await _existence.ExistsAsync(request.EntityTypeKey, decrypted.Value, tenantId, ct);
            if (!exists)
            {
                var entityDisplayName = _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                    ? entityType.DisplayNameAr
                    : entityType.DisplayNameEn;
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]);
            }

            ownerId = decrypted.Value;
        }

        var allDefinitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);

        // ── Tier 1 field-level security, read side (pre-plan rulings R1, R2, R3) ──
        //
        // THIS shape is why enforcement cannot live in the response middleware. The
        // middleware nulls JSON properties BY NAME, and this query returns a LIST of
        // EntityCustomFieldValueResponse where the field's key is a property VALUE
        // (`Key`) and the datum sits under `Value`. No property is named after the field,
        // so the only matchable name is `Value` itself -- restricting which would null
        // every field's value on the entity type. The table-shaped sibling query happens
        // to be addressable that way; this one is structurally not.
        //
        // The entry is omitted rather than value-nulled, so the form does not render a
        // control for a field the caller may not see. That is also what makes the write
        // path safe: an omitted definition is one the client never learns about, and the
        // save handler skips restricted keys rather than treating their absence as a
        // clear (slice 2).
        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        IReadOnlyList<CustomField> definitions =
            restrictedKeys.Count == 0
                ? allDefinitions
                : allDefinitions.Where(d => !restrictedKeys.Contains(d.Key)).ToList();

        // Grouped, not a bare ToDictionary: the global tenant filter surfaces both a
        // tenant-scoped row and a global (TenantId == null) row for the same
        // field id when both legitimately exist (same convention as CustomField
        // itself -- see CustomFieldConfiguration.cs). A bare .ToDictionary(...)
        // throws ArgumentException the moment that happens; GroupBy can't produce
        // duplicate keys, and the tenant-scoped row wins over the inherited global
        // one when both are present.
        Dictionary<Guid, CustomFieldValue> valuesByFieldId = new();
        Dictionary<Guid, EntityFieldValue> entityValuesByFieldId = new();

        // useCutover is only meaningful once there's an owner to look values up for --
        // when ownerId is null both dictionaries above stay empty regardless of the
        // branch choice, so the check (including the async feature-checker call) is
        // scoped inside this block rather than computed unconditionally above it.
        var useCutover = false;
        if (ownerId is not null)
        {
            // Wave 1 Step 1.4 (D18/D19/D24): definitions always come from CustomField
            // above. Only the VALUE source branches, per tenant per entity type. The
            // config-driven kill switch (_cutoverOptions.Value.Enabled) is checked
            // first: it's synchronous and the one guaranteed-safe default (false),
            // independent of IFeatureChecker's own fail-open behavior in two of this
            // codebase's three implementations -- so when it's off, nothing else is
            // even evaluated, no feature-checker call, no tenant check needed. Once
            // past that, checked fresh on every request (the flag can flip live -- see
            // C11 for the up-to-~30-minute propagation caveat this does NOT try to work
            // around). No ambient tenant (platform/global context) has nothing to check
            // the flag against -- stays on the old shape, same as the flag simply being
            // off.
            useCutover = _cutoverOptions.Value.Enabled
                && IsEntityTypeRegisteredForCutover(request.EntityTypeKey)
                && _currentUser.TenantId is { } tid
                && await _featureChecker.IsEnabledAsync(
                    tid, CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey), ct);

            if (useCutover)
            {
                entityValuesByFieldId = (await _entityFieldValues.GetByOwnerAsync(request.EntityTypeKey, ownerId.Value, ct))
                    .GroupBy(v => v.FieldDefinitionId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());
            }
            else
            {
                valuesByFieldId = (await _values.GetByOwnerAsync(request.EntityTypeKey, ownerId.Value, ct))
                    .GroupBy(v => v.CustomFieldId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());
            }
        }

        // -- Wave 5 row 5.3: visibility rules, read side (ruling R10) ----------------------------
        //
        // Values are projected FIRST, into one map, because a rule reads a SIBLING field's value --
        // so the whole record has to exist in comparable form before any field's visibility can be
        // decided. Then evaluate once. Then build the responses.
        var scalarByDefinitionId = new Dictionary<Guid, object?>();
        // OrdinalIgnoreCase as ruling R16 pins, matching the evaluator's contract and Tier 1's
        // restriction sets.
        var valuesByKey = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in definitions)
        {
            var scalar = useCutover
                ? ProjectScalar(definition, entityValuesByFieldId.GetValueOrDefault(definition.Id))
                : ProjectScalar(definition, valuesByFieldId.GetValueOrDefault(definition.Id));
            scalarByDefinitionId[definition.Id] = scalar;
            valuesByKey[definition.Key] = scalar;
        }

        // The RESTRICTION-FILTERED definition set, deliberately. A rule whose operand the caller may
        // not read is refused at configuration time (ruling R7), so filtering cannot change any rule's
        // outcome -- while evaluating over the UNFILTERED set would let the presence of a dependent
        // field disclose a restricted operand's value, an inference channel on the boundary Tier 1
        // exists to hold.
        var ruleInputs = await _visibilityRules.LoadAsync(definitions, null, ct);
        var visibility = ruleInputs.Count == 0
            ? FieldVisibilityResult.NothingHidden
            : _visibility.Evaluate(ruleInputs, valuesByKey);

        // WHEN THERE IS NO OWNER (the create-form shape) every value above is null, so every
        // conditional field evaluates to hidden. That is correct for an empty record -- and it is
        // exactly why the rules themselves travel in the response: the server cannot re-evaluate as
        // the user types, so the client does it, and reveals the field the moment its operand is
        // filled. See FieldVisibilityRuleDescriptor.
        var descriptorsByKey = BuildDescriptorsByTargetKey(ruleInputs);

        return definitions
            .Select(definition => BuildResponse(
                definition,
                scalarByDefinitionId.GetValueOrDefault(definition.Id),
                visibility.HiddenFieldKeys.Contains(definition.Key),
                descriptorsByKey.GetValueOrDefault(definition.Key)))
            .ToList();
    }

    /// <summary>
    /// Groups the loaded rules by target field, as the client-facing descriptor shape.
    ///
    /// A rule that cannot be PARSED contributes no descriptor, on purpose. The evaluator has already
    /// hidden its target server-side (a malformed rule hides, it does not get ignored), and shipping an
    /// unreadable expression to the client would only let it draw a different conclusion from the same
    /// broken data. The field stays hidden and the operator sees the reason in the logs.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<FieldVisibilityRuleDescriptor>>
        BuildDescriptorsByTargetKey(IReadOnlyList<FieldVisibilityRuleInput> ruleInputs)
    {
        var byKey = new Dictionary<string, IReadOnlyList<FieldVisibilityRuleDescriptor>>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var input in ruleInputs)
        {
            if (input.RuleType != CustomFields.Domain.Enums.FieldVisibilityRuleType.Context)
            {
                continue;
            }

            if (!FieldVisibilityExpression.TryParse(input.ExpressionJson, out var expression, out _))
            {
                continue;
            }

            var descriptor = new FieldVisibilityRuleDescriptor(
                expression!.VisibleWhen.FieldKey,
                FieldVisibilityExpression.ToWireOperator(expression.VisibleWhen.Operator),
                expression.VisibleWhen.Value,
                input.Priority);

            if (byKey.TryGetValue(input.TargetFieldKey, out var existing))
            {
                ((List<FieldVisibilityRuleDescriptor>)existing).Add(descriptor);
            }
            else
            {
                byKey[input.TargetFieldKey] = new List<FieldVisibilityRuleDescriptor> { descriptor };
            }
        }

        return byKey;
    }

    // TryGet (not Get): a GET has no user input to reject on an unmapped ValueType --
    // unlike the write side's clean 400, there's nothing here to return a Validation
    // error for. Get() throwing InvalidOperationException would turn one corrupt/
    // out-of-range persisted ValueType into an unhandled 500 for the whole request.
    // Falling back to null instead reproduces CustomFieldScalarExtractor's deleted
    // `_ => null` default arm exactly -- true zero-behavior-change, not just
    // "faithful port that happens to change this one edge case" (task-8 review Item 1).
    private object? ProjectScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private object? ProjectScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private EntityCustomFieldValueResponse BuildResponse(
        CustomField definition,
        object? scalar,
        bool isHidden,
        IReadOnlyList<FieldVisibilityRuleDescriptor>? rules)
    {
        // D18: options list ALWAYS from CustomField.Options, regardless of which
        // shape the scalar came from -- FieldOption rows go stale on any post-creation
        // Options edit (D14, Step 1.3), so they are never a safe source for this list.
        // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
        // (SelectOptionsOwnership.OwnsOptions), replacing the hardcoded
        // `== CustomFieldValueType.Select` this gate used to compare directly.
        var options = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null;
        // Derived by the SAME parser from the SAME ownership gate, so the two lists cannot drift out
        // of positional alignment.
        var optionsAr = _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
            : null;

        return new EntityCustomFieldValueResponse(
            _idEncryption.Encrypt(definition.Id),
            definition.Key,
            definition.LabelEn,
            definition.LabelAr,
            definition.PlaceholderEn,
            definition.PlaceholderAr,
            definition.ValueType,
            definition.IsRequired,
            options,
            optionsAr,
            definition.SortOrder,
            // NULLED when hidden, which is the server-side control. The client's own evaluation of the
            // rules below is a rendering hint layered on top, never the boundary -- exactly the
            // relationship Tier 1's client-side column filtering has to its server-side filter.
            isHidden ? null : scalar,
            isHidden,
            rules,
            // Wave 4 follow-up: what a reference field's picker should offer. Resolved through the same
            // registry-driven capability helper the write side's gate uses, so the type a client is
            // offered and the type its submission is checked against can never be two different
            // answers. Null for every non-reference type, so this needs no ValueType branch here --
            // and NOT gated on isHidden: a hidden field's VALUE is withheld, but its shape still
            // travels (the rules do too, right above), because the client has to be able to render the
            // control the moment a rule reveals it.
            _registry.ResolveTargetEntityType(definition.ValueType, definition.ReferenceTargetEntityTypeKey));
    }
}
