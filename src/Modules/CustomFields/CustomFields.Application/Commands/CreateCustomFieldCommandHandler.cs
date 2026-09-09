using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Handler for <see cref="CreateCustomFieldCommand"/>. Validates the target
/// entity-type key against the cross-module registry, enforces per-(tenant,
/// entity-type,key) uniqueness, and stamps the current tenant.
/// </summary>
public sealed class CreateCustomFieldCommandHandler : IRequestHandler<CreateCustomFieldCommand, Result<string>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly IFieldRestrictionQuery _fieldRestrictions;
    private readonly ICustomFieldScopePolicy _scopePolicy;
    private readonly IOptionSetRepository? _sets;
    private readonly IOptionSetVersionRepository? _setVersions;
    private readonly IOptionSetItemRepository? _items;

    public CreateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry,
        IFieldGroupRepository fieldGroups,
        IFieldRestrictionQuery fieldRestrictions,
        ICustomFieldScopePolicy scopePolicy,
        IOptionSetRepository? sets = null,
        IOptionSetVersionRepository? setVersions = null,
        IOptionSetItemRepository? items = null)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _l = localizer;
        _featureChecker = featureChecker;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
        _fieldGroups = fieldGroups;
        _fieldRestrictions = fieldRestrictions;
        _scopePolicy = scopePolicy;
        _sets = sets;
        _setVersions = setVersions;
        _items = items;
    }

    public async Task<Result<string>> Handle(CreateCustomFieldCommand request, CancellationToken ct)
    {
        // The entity-type key must be a registered, valid cross-module key -- checked
        // before the quota below so an unknown key fails with the right error instead
        // of a quota message that has nothing to do with the actual problem.
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        // Wave 2 Step 2.4 (ruling D1): request.ValueType is a client-supplied enum, and
        // System.Text.Json's globally-registered JsonStringEnumConverter (ServiceExtensions.cs)
        // is constructed with no arguments -- AllowIntegerValues defaults to true. For a JSON
        // number token, STJ's enum converter casts the raw integer straight onto the enum's
        // underlying type without checking CLR enum-member membership, so a body like
        // {"valueType": 999, ...} deserializes successfully into an out-of-range
        // CustomFieldValueType and reaches this handler untouched -- confirmed end-to-end by
        // this task's own investigation, not assumed (see d1-report.md). CreateCustomFieldRequest.cs
        // carries no [EnumDataType]-style guard to catch it earlier either. Left unchecked, the
        // options-ownership gate below is not a substitute: OwnsOptions/TryGet degrades
        // gracefully to false for an unmapped type (by design, same posture as every other real
        // consumer in this module), so a caller that sends no Options for a bogus ValueType would
        // otherwise sail straight through to persistence. Explicit, intentional check here --
        // same TryGet-not-Get discipline SaveEntityCustomFieldValuesCommandHandler.cs already
        // established (M-1) -- instead of relying on an implicit side effect of JSON converter
        // configuration that could change out from under this.
        if (!_registry.TryGet(request.ValueType, out var handler) || handler is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unsupportedValueType", new { valueType = request.ValueType }]);
        }

        var scope = _scopePolicy.ResolveCreateScope(request.Scope, request.IsGlobal);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var resolvedTenantId = scope.Value.TenantId;
        var isGloballyAvailable = scope.Value.IsGloballyAvailable;

        if (resolvedTenantId is { } tenantId)
        {
            var maxFields = await _featureChecker.GetLimitAsync(tenantId, "CustomFields.Fields.MaxPerTenant", ct);
            if (maxFields >= 0)
            {
                var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
                if (currentCount >= maxFields)
                {
                    return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum custom fields limit reached ({maxFields}).");
                }
            }
        }

        Guid? resolvedOptionSetVersionId = null;
        List<CustomFields.Domain.Entities.OptionSetItem>? optionSetItems = null;

        if (!string.IsNullOrWhiteSpace(request.OptionSetVersionId))
        {
            if (!_registry.OwnsOptions(request.ValueType))
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.optionSetNotAllowedForType"]);
            }

            if (_setVersions is null || _sets is null || _items is null)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, "Option set repositories not available.");
            }

            var decryptedVersionId = _idEncryption.TryDecrypt(request.OptionSetVersionId);
            if (decryptedVersionId is null || decryptedVersionId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity(OptionSets.OptionSetRefusals.VersionEntity) }]);
            }

            var optionSetVersion = await _setVersions.GetByIdAsync(decryptedVersionId.Value, ct);
            if (optionSetVersion is null || optionSetVersion.IsDeleted || optionSetVersion.Status != FieldVersionStatus.Published)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSets.OptionSetRefusals.VersionEntity));
            }

            var optionSet = await _sets.GetByIdAsync(optionSetVersion.OptionSetId, ct);
            if (optionSet is null || optionSet.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSets.OptionSetRefusals.SetEntity));
            }

            if (resolvedTenantId is null && optionSet.TenantId is not null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.platformFieldCannotBindTenantOptionSet"]);
            }

            if (resolvedTenantId is not null && optionSet.TenantId is not null && optionSet.TenantId != resolvedTenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSets.OptionSetRefusals.SetEntity));
            }

            resolvedOptionSetVersionId = optionSetVersion.Id;
            var fetchedItems = await _items.GetByVersionIdAsync(resolvedOptionSetVersionId.Value, ct);
            if (fetchedItems.Count == 0)
            {
                return Error.Validation(ErrorCodes.Required, _l["customFields.optionSets.itemsRequired"]);
            }
            optionSetItems = fetchedItems.ToList();
        }

        // Select fields must ship their allowed options; non-Select fields must not.
        // When OptionSetVersionId is supplied, options are provided by the option set, so manual options are not required.
        if (resolvedOptionSetVersionId is null)
        {
            var optionsError = _registry.ValidateOptionsOwnership(request.ValueType, request.Options, _l);
            if (optionsError is not null)
            {
                return optionsError;
            }
        }

        // Wave 2 Step 2.5 Task 2 (D4): a validator may only be attached to a
        // Text field, and only a member of the closed ValidatorKind enum.
        // Create reads request.ValueType -- there is no persisted entity yet.
        var validatorError = ValidatorKindOwnership.ValidateValidator(
            request.ValueType, request.ValidatorKind, request.ValidatorParam, _l);
        if (validatorError is not null)
        {
            return validatorError;
        }

        // Wave 4 follow-up: the per-definition reference target pin. Routed through the ONE shared
        // registry-driven gate this handler and UpdateCustomFieldCommandHandler both call, for the same
        // reason the options and validator gates above are shared -- this module has twice shipped a
        // bug caused by Create and Update keeping hand-copies of one rule.
        //
        // Returns the value to PERSIST, not just a pass/fail: the gate resolves the key through
        // IEntityTypeRegistry and hands back the registry's canonical casing, so a definition never
        // stores whatever casing the admin's client happened to send. Assigned to the entity below from
        // this result, never from request.ReferenceTargetEntityTypeKey -- taking the raw request value
        // after a successful check is how a normalizing gate silently stops normalizing.
        //
        // Runs BEFORE the uniqueness pre-check and the quota lookups it follows for the same reason the
        // entity-type check at the top does: a misconfigured pin should be reported as a misconfigured
        // pin, not as a conflict or a quota message that has nothing to do with the actual problem.
        var referenceTarget = _registry.NormalizeTargetEntityType(
            request.ValueType, request.ReferenceTargetEntityTypeKey, _l);
        if (referenceTarget.IsFailure)
        {
            return referenceTarget.Error;
        }

        // Uniqueness is scoped per (tenant, entity-type, key) — tenant applied by the DbContext filter.
        // A global field would be visible alongside every tenant's private
        // fields, so creating one with an existing tenant key would make a
        // form's key-to-definition mapping ambiguous. Platform-only fields do
        // not overlap tenant visibility and are intentionally excluded.
        if (isGloballyAvailable
            && await _repository.TenantKeyExistsAsync(request.EntityTypeKey, request.Key, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }
        if (await _repository.KeyExistsAsync(request.EntityTypeKey, request.Key, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        // Tier 1 field-level security, ruling R6, the CREATE half of the guard. A
        // required field with no stored value can never satisfy a caller who is
        // restricted from supplying it -- SaveEntityCustomFieldValuesCommandHandler's
        // required check has no branch that treats "restricted" as "satisfied". This is
        // the config-time backstop for a combination that would otherwise only surface
        // as an unsavable record the first time the wrong caller tries to save one.
        //
        // Only checked when IsRequired is true: an optional field can be restricted
        // freely, so there is nothing to guard on the other value of this flag.
        //
        // Resolved via _entityTypes.Get, not the IsRegistered check above -- IsRegistered
        // only proves the key exists, Get is needed for PermissionResource. A resource
        // that fails to resolve here skips the check rather than blocking the create:
        // this guard exists to prevent a specific unsavable-record shape, and it must
        // never itself become a reason a legitimate create cannot proceed.
        if (request.IsRequired)
        {
            var resource = _entityTypes.Get(request.EntityTypeKey)?.PermissionResource;
            if (resource is not null)
            {
                var restrictedElsewhere = await _fieldRestrictions.GetFieldsRestrictedByAnyoneAsync(
                    resource, ct);
                if (restrictedElsewhere.Contains(request.Key))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.requiredFieldIsRestricted", new { key = request.Key }]);
                }
            }
        }

        // Wave 5 row 5.2: optional group assignment. FieldGroupId lives ONLY on
        // FieldDefinition (already a real column, added ahead of time in Wave 1.1
        // precisely so this wave needs no migration) — CustomField itself has no such
        // column, so this value is never stored on `entity` below, only on the
        // FieldDefinition twin further down. See CreateFieldGroupCommandHandler's
        // module and this handler's own doc comment for the full "why" (R13 precedent
        // ran the other direction: ValidatorKind/ValidatorParam live only on
        // CustomField because FieldVersion had nothing to mirror them onto; here it is
        // the reverse — FieldDefinition already has the column and CustomField does
        // not, so the unmirrored side is CustomField instead).
        Guid? resolvedFieldGroupId = null;
        if (!string.IsNullOrEmpty(request.FieldGroupId))
        {
            var decryptedGroupId = _idEncryption.TryDecrypt(request.FieldGroupId);
            if (decryptedGroupId is null || decryptedGroupId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]);
            }

            var group = await _fieldGroups.GetByIdAsync(decryptedGroupId.Value, ct);
            if (group is null || group.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            // Same cross-tenant posture as the IsGlobal gate above: a field may only be
            // assigned into its OWN tenant's private group or a platform-owned
            // (TenantId == null) group inherited by every tenant — never another
            // tenant's private group. Treated as NotFound to avoid leaking existence.
            if (group.TenantId.HasValue && group.TenantId != resolvedTenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.EntityTypeKey != request.EntityTypeKey)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.groups.entityTypeMismatch"]);
            }

            resolvedFieldGroupId = group.Id;
        }

        var resolvedOptions = request.Options;
        var resolvedOptionsAr = request.OptionsAr;
        if (resolvedOptionSetVersionId is not null && optionSetItems is not null)
        {
            var enList = optionSetItems.Select(x => x.LabelEn).ToArray();
            var arList = optionSetItems.Select(x => x.LabelAr ?? x.LabelEn).ToArray();
            resolvedOptions = string.Join("\n", enList);
            resolvedOptionsAr = string.Join("\n", arList);
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId,
            IsGloballyAvailable = isGloballyAvailable,
            EntityTypeKey = request.EntityTypeKey,
            Key = request.Key,
            LabelEn = request.LabelEn,
            LabelAr = request.LabelAr,
            PlaceholderEn = request.PlaceholderEn,
            PlaceholderAr = request.PlaceholderAr,
            ValueType = request.ValueType,
            IsRequired = request.IsRequired,
            // Wave 2 Step 2.1 Task 10 (L1, carried forward from Task 9's review): this
            // persistence decision is a SEPARATE concern from the validation gate above
            // (already registry-driven since Task 9) -- both used to independently
            // hardcode `== CustomFieldValueType.Select`, which could silently diverge for
            // a future non-boolean options-owning type. Now both share the same
            // registry-driven SelectOptionsOwnership.OwnsOptions check.
            Options = _registry.OwnsOptions(request.ValueType) ? resolvedOptions : null,
            // Gated on the SAME ownership check as Options: a type that owns no options must not carry
            // orphan Arabic labels either, or an edit that later flips the type would resurrect them.
            OptionsAr = _registry.OwnsOptions(request.ValueType) ? resolvedOptionsAr : null,
            // R4: coerce "" -> null server-side before persistence (Oracle already
            // coerces "" to NULL on write -- IsNullOrWhiteSpace above in the gate,
            // and this normalization, keep the invariant true identically on all
            // three providers instead of only holding on two of them).
            ValidatorKind = request.ValidatorKind,
            ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam) ? null : request.ValidatorParam,
            // The GATE's output (canonical registry key, or null for unpinned), never the raw request
            // value -- see the gate call above. Null for every value type that targets nothing, because
            // the gate refuses a non-null one outright rather than letting it be stored and ignored.
            ReferenceTargetEntityTypeKey = referenceTarget.Value,
            SortOrder = request.SortOrder,
            IsActive = true,
            // Wave 6 ruling R10: the classification write path. Both are copied through to the
            // FieldDefinition twin by the bundle builder below, which used to hardcode them --
            // IsExportable to false, which would have made an exporter honouring it emit zero
            // columns. Not gated on anything: classification applies to every value type.
            Sensitivity = request.Sensitivity,
            IsExportable = request.IsExportable,
            // The bundle builder copies this into FieldVersion.PublishedAtUtc below, and it
            // must read a real timestamp: HandleAuditableEntities (BaseDbContext) only stamps
            // CreatedAt for EntityState.Added entities inside SaveChangesAsync, which runs
            // after Build() below would otherwise have already read the CLR default
            // (DateTime.MinValue). HandleAuditableEntities still overwrites this with a fresh
            // DateTime.UtcNow at save time regardless, so the persisted CustomField.CreatedAt
            // ends up a few microseconds later than the value FieldVersion.PublishedAtUtc
            // captured -- that skew is harmless.
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(entity, ct);

        // D13: every new CustomField immediately gets its blueprint-shape
        // twin, committed in the SAME SaveChangesAsync call below -- never
        // a separate scope/transaction (Global Constraint C4). Without
        // this, EntityFieldValue's non-nullable FieldDefinitionId/
        // FieldVersionId FKs would have no target for any field created
        // after Step 1.3 ships, and Step 1.3's own dual-write exists
        // precisely to prevent that gap from ever opening.
        var bundle = _bundleBuilder.Build(entity);
        // FieldDefinitionBundleBuilder.Build hardcodes FieldGroupId = null (it has no
        // knowledge of groups) -- this is the one place that overrides it post-build,
        // rather than threading a group id through the builder's shared, generic
        // construction path used by every other caller (BackfillFieldDefinitionsCommandHandler
        // included) that has no group concept at all.
        bundle.Definition.FieldGroupId = resolvedFieldGroupId;

        if (resolvedOptionSetVersionId is not null && optionSetItems is not null)
        {
            bundle.Version.OptionSetVersionId = resolvedOptionSetVersionId;
            var materializedOptions = new List<CustomFields.Domain.Entities.FieldOption>();
            for (var i = 0; i < optionSetItems.Count; i++)
            {
                var item = optionSetItems[i];
                materializedOptions.Add(new CustomFields.Domain.Entities.FieldOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = resolvedTenantId,
                    FieldVersionId = bundle.Version.Id,
                    OptionSetItemId = item.Id,
                    Key = item.Key,
                    LabelEn = item.LabelEn,
                    LabelAr = item.LabelAr,
                    Color = item.Color,
                    IconKey = item.IconKey,
                    SortOrder = i,
                    Status = item.Status,
                    ConcurrencyStamp = Guid.NewGuid(),
                });
            }
            bundle = new FieldDefinitionBundle(bundle.Definition, bundle.Version, materializedOptions);
        }

        await _fieldDefinitions.AddAsync(bundle.Definition, ct);
        await _fieldVersions.AddAsync(bundle.Version, ct);
        foreach (var option in bundle.Options)
        {
            await _fieldOptions.AddAsync(option, ct);
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase) == true)
        {
            // The KeyExistsAsync pre-check above is TOCTOU-vulnerable: two concurrent
            // Creates for the same (tenant, entityType, key) can both pass it, then race
            // on SaveChangesAsync. The loser hits the DB-level unique index
            // (CustomFieldConfiguration.cs) instead of the pre-check, so it must be
            // caught here too -- same pattern as CreateTenantCommandHandler.cs.
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        return _idEncryption.Encrypt(entity.Id);
    }
}
