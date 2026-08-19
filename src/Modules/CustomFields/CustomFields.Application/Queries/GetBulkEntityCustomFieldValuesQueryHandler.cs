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
/// Handler for GetBulkEntityCustomFieldValuesQuery. Same three security gates
/// as the single-owner query (entity type registered, caller holds the owner
/// resource's view permission, each owner id exists in the caller's tenant),
/// gate 3 applied as ONE batched existence query via
/// IEntityExistenceRegistry.ExistsBatchAsync rather than N per-id round trips
/// (fanning out concurrently over one scoped DbContext previously threw
/// InvalidOperationException on any page with 2+ rows).
/// </summary>
public sealed class GetBulkEntityCustomFieldValuesQueryHandler
    : IRequestHandler<GetBulkEntityCustomFieldValuesQuery, Result<BulkEntityCustomFieldValuesResponse>>
{
    // Mirrors the pagination page-size cap used elsewhere in this codebase
    // (CustomFieldsController caps pageSize to 100) -- a table page is never
    // remotely this large; this exists to reject abuse, not real usage.
    private const int MaxOwnerIds = 100;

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

    public GetBulkEntityCustomFieldValuesQueryHandler(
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
    /// Wave 1 Step 1.4 final-review Fix 2: same code-level allow-list guard as
    /// GetEntityCustomFieldValuesQueryHandler.IsEntityTypeRegisteredForCutover -- an
    /// entity type whose flag was never registered in any module's
    /// IModuleFeatureProvider.GetFeatures() can never cut over here, independent of
    /// IFeatureChecker's own fail-open behavior under two of this codebase's three
    /// implementations.
    /// </summary>
    private bool IsEntityTypeRegisteredForCutover(string entityTypeKey) =>
        _featureProviders
            .SelectMany(p => p.GetFeatures())
            .Any(f => f.Key == CustomFieldsCutoverFlags.FlagNameFor(entityTypeKey));

    public async Task<Result<BulkEntityCustomFieldValuesResponse>> Handle(
        GetBulkEntityCustomFieldValuesQuery request,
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

        if (request.OwnerIds.Count > MaxOwnerIds)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.values.tooManyOwnerIds", new { max = MaxOwnerIds }]);
        }

        var allDefinitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);

        // ── Tier 1 field-level security, read side (pre-plan rulings R1, R2, R3) ──
        //
        // A restricted definition is OMITTED here, once, and every use below therefore
        // sees only the visible set: the `Columns` header list, both per-owner value
        // loops, and the empty short-circuit. Filtering in one place rather than at each
        // use is the point -- a column present whose key is missing from the value map
        // (or the reverse) is exactly the drift that produces a blank column an operator
        // cannot explain.
        //
        // Omitted, not nulled: this mirrors what the shipped mechanism does for a
        // screen's static fields (the column disappears), and a labelled column of
        // blanks would both announce the field's existence and be indistinguishable
        // from "no value set". The caller cannot tell a restricted field from one that
        // does not exist, which is the correct trade and the existing behaviour.
        //
        // This shape is also addressable by the response middleware, since the field key
        // IS a JSON property name here -- but the form-shaped sibling query is not, so
        // enforcement lives in the handlers for both. See ICustomFieldRestrictionResolver.
        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        IReadOnlyList<CustomField> definitions =
            restrictedKeys.Count == 0
                ? allDefinitions
                : allDefinitions.Where(d => !restrictedKeys.Contains(d.Key)).ToList();

        if (request.OwnerIds.Count == 0 || definitions.Count == 0)
        {
            // No columns to show, or nothing to show them for -- skip the
            // decrypt/existence/values round trip entirely.
            return new BulkEntityCustomFieldValuesResponse(
                definitions.Select(ToColumn).ToList(),
                new Dictionary<string, IReadOnlyDictionary<string, object?>>());
        }

        // Decrypt every requested id up front, remembering which raw string each
        // decrypted Guid came from so the response can be keyed by the caller's
        // own id strings. A malformed id is dropped silently here (not failed) --
        // same "one bad id doesn't sink the whole request" reasoning as gate 3.
        var idsByGuid = new Dictionary<Guid, string>();
        foreach (var raw in request.OwnerIds)
        {
            var decrypted = _idEncryption.TryDecrypt(raw);
            if (decrypted is { } guid && guid != Guid.Empty && !idsByGuid.ContainsKey(guid))
            {
                idsByGuid[guid] = raw;
            }
        }

        var tenantId = _currentUser.EffectiveTenantId;
        // Skip the registry dispatch entirely when every requested id was malformed
        // (idsByGuid empty) -- same "don't do a wasted round trip for nothing" reasoning
        // as the empty-OwnerIds/no-definitions short-circuit above, and preserves the old
        // Task.WhenAll-over-zero-items behavior (zero existence-check calls, not one call
        // with an empty id list).
        var existingIds = idsByGuid.Count == 0
            ? new HashSet<Guid>()
            : await _existence.ExistsBatchAsync(request.EntityTypeKey, idsByGuid.Keys.ToList(), tenantId, ct);
        var verifiedIds = idsByGuid.Keys.Where(existingIds.Contains).ToList();

        // Same TenantId-wins-over-global convention as the single-owner handler,
        // grouped per owner first, then per field within that owner's rows.
        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner = new();
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner = new();

        // useCutover is only meaningful once there are verified owners to look values up
        // for -- when verifiedIds is empty both dictionaries above stay empty regardless
        // of the branch choice, so the check (including the async feature-checker call)
        // is scoped inside this block rather than computed unconditionally above it.
        var useCutover = false;
        if (verifiedIds.Count > 0)
        {
            // Wave 1 Step 1.4 (D18/D19/D24): same single per-request flag check as the
            // single-owner handler -- request.EntityTypeKey is fixed for the whole call,
            // so this is checked once, not once per owner. The config-driven kill switch
            // (_cutoverOptions.Value.Enabled) is checked first: it's synchronous and the
            // one guaranteed-safe default (false), independent of IFeatureChecker's own
            // fail-open behavior in two of this codebase's three implementations -- so
            // when it's off, nothing else is even evaluated, no feature-checker call, no
            // tenant check needed. Once past that, checked fresh on every request (the
            // flag can flip live). No ambient tenant (platform/global context) has
            // nothing to check the flag against -- stays on the old shape, same as the
            // flag simply being off.
            useCutover = _cutoverOptions.Value.Enabled
                && IsEntityTypeRegisteredForCutover(request.EntityTypeKey)
                && _currentUser.TenantId is { } tid
                && await _featureChecker.IsEnabledAsync(
                    tid, CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey), ct);

            if (useCutover)
            {
                var rows = await _entityFieldValues.GetByOwnersAsync(request.EntityTypeKey, verifiedIds, ct);
                entityValuesByOwner = rows
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        ownerGroup => ownerGroup.Key,
                        ownerGroup => ownerGroup
                            .GroupBy(v => v.FieldDefinitionId)
                            .ToDictionary(fieldGroup => fieldGroup.Key, fieldGroup => fieldGroup
                                .OrderByDescending(v => v.TenantId.HasValue)
                                .First()));
            }
            else
            {
                var rows = await _values.GetByOwnersAsync(request.EntityTypeKey, verifiedIds, ct);
                valuesByOwner = rows
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        ownerGroup => ownerGroup.Key,
                        ownerGroup => ownerGroup
                            .GroupBy(v => v.CustomFieldId)
                            .ToDictionary(fieldGroup => fieldGroup.Key, fieldGroup => fieldGroup
                                .OrderByDescending(v => v.TenantId.HasValue)
                                .First()));
            }
        }

        // -- Wave 5 row 5.3: visibility rules, read side, PER RECORD (ruling R10) ----------------
        //
        // Loaded ONCE, outside the owner loop: rules are configuration and do not vary per record --
        // only their OUTCOME does. Evaluation itself is CPU-only, so per-record cost is a comparison
        // per rule, not a query.
        //
        // The restriction-FILTERED definition set, for the same reason as the single-owner handler: a
        // rule whose operand the caller cannot read is refused at configuration time (ruling R7), so
        // filtering cannot change an outcome, while using the unfiltered set would turn the presence
        // of a dependent field into an oracle for a restricted operand's value.
        var ruleInputs = await _visibilityRules.LoadAsync(definitions, null, ct);

        var response = new Dictionary<string, IReadOnlyDictionary<string, object?>>();
        var hiddenByOwnerId = new Dictionary<string, IReadOnlySet<string>>();
        foreach (var ownerId in verifiedIds)
        {
            var rawId = idsByGuid[ownerId];
            var byKey = new Dictionary<string, object?>();

            if (useCutover)
            {
                var fieldMap = entityValuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, EntityFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                }
            }
            else
            {
                var fieldMap = valuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, CustomFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                }
            }

            if (ruleInputs.Count > 0)
            {
                // A SEPARATE case-insensitive view rather than making `byKey` itself
                // OrdinalIgnoreCase. The evaluator's contract requires case-insensitive lookup
                // (ruling R16), but `byKey` is a response payload whose keys come from the database,
                // where Key uniqueness is provider-collation-dependent -- so two definitions CAN
                // differ only by case, and an OrdinalIgnoreCase dictionary would throw building it.
                // Indexer assignment into this view overwrites instead, which degrades one contrived
                // pair rather than failing the whole request.
                var comparable = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in byKey)
                {
                    comparable[pair.Key] = pair.Value;
                }

                var visibility = _visibility.Evaluate(ruleInputs, comparable);
                if (visibility.HiddenFieldKeys.Count > 0)
                {
                    foreach (var definition in definitions)
                    {
                        if (visibility.HiddenFieldKeys.Contains(definition.Key))
                        {
                            // The server-side control: the cell comes back empty. The parallel
                            // hidden-key channel below only tells the client WHY.
                            byKey[definition.Key] = null;
                        }
                    }

                    hiddenByOwnerId[rawId] = visibility.HiddenFieldKeys;
                }
            }

            response[rawId] = byKey;
        }

        // Columns are deliberately NOT rule-filtered: a column exists once per result set while
        // visibility varies per row, so dropping one would hide the field for every record because it
        // was hidden for one. Every surviving definition keeps its column and its per-owner entry.
        return new BulkEntityCustomFieldValuesResponse(
            definitions.Select(ToColumn).ToList(),
            response,
            hiddenByOwnerId.Count == 0 ? null : hiddenByOwnerId);
    }

    // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
    // (SelectOptionsOwnership.OwnsOptions), replacing the hardcoded
    // `== CustomFieldValueType.Select` this gate used to compare directly.
    private CustomFieldColumnResponse ToColumn(CustomField definition) => new(
        _idEncryption.Encrypt(definition.Id),
        definition.Key,
        definition.LabelEn,
        definition.LabelAr,
        definition.ValueType,
        _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null,
        // Same ownership gate and the same parser, so the two lists are derived identically and stay
        // positionally aligned. A field with no Arabic translations yields an empty array rather than
        // a ragged one.
        _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
            : null,
        definition.SortOrder);

    // TryGet (not Get): the response for this whole batch (up to MaxOwnerIds = 100
    // owners) is only returned after the full nested owner/definition loop above
    // completes. ValueType lives on the shared field definition, so Get() throwing
    // InvalidOperationException on one corrupt/out-of-range persisted ValueType would
    // discard every unrelated owner's data in the batch, not just the one field --
    // strictly worse than the single-owner handler's equivalent case (task-8 review
    // Item 1). Falling back to null instead reproduces CustomFieldScalarExtractor's
    // deleted `_ => null` default arm exactly for that one field/owner cell.
    private object? ToScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private object? ToScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;
}
