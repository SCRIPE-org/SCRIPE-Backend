using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateCustomFieldCommand"/>. Updates display/behaviour
/// metadata only — the entity-type key and machine key are immutable after
/// creation to keep already-stored values addressable.
/// </summary>
public sealed class UpdateCustomFieldCommandHandler : IRequestHandler<UpdateCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IFieldRestrictionQuery _fieldRestrictions;

    public UpdateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IValueTypeHandlerRegistry registry,
        IFieldGroupRepository fieldGroups,
        IEntityTypeRegistry entityTypes,
        IFieldRestrictionQuery fieldRestrictions)
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _registry = registry;
        _fieldGroups = fieldGroups;
        _entityTypes = entityTypes;
        _fieldRestrictions = fieldRestrictions;
    }

    public async Task<Result> Handle(UpdateCustomFieldCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]);
        }
        var id = decrypted.Value;

        // GetByIdAsync runs under the tenant global filter, so another tenant's PRIVATE
        // id resolves to null. But the filter also admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin could still resolve a shared
        // global definition by id.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Ownership guard: a tenant principal must only mutate its OWN tenant's rows —
        // never a shared global (TenantId=null) or another tenant's field. Treat as
        // NotFound to avoid leaking existence. System principals (no TenantId) may
        // manage global definitions.
        if (_currentUser.TenantId.HasValue && entity.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Select fields must keep their options; non-Select fields must not carry any.
        // Wave 2 Step 2.1 Task 9: this used to be an independent inline copy of the
        // same two checks CreateCustomFieldCommandHandler.ValidateOptions ran --
        // flagged by the pre-plan analysis as a live drift risk between the two.
        // Both handlers now call the ONE shared, registry-driven check instead.
        var optionsError = _registry.ValidateOptionsOwnership(entity.ValueType, request.Options, _l);
        if (optionsError is not null)
        {
            return optionsError;
        }

        // Wave 2 Step 2.5 Task 2 (D4, TRAP 3): MUST read entity.ValueType, never
        // a client-supplied one -- UpdateCustomFieldCommand carries no ValueType
        // property at all for exactly this reason. The edit form's hidden
        // valueType field exists only to drive the client's own isVisible
        // logic; trusting it here would let an admin attach a validator to a
        // Number field by editing a hidden input.
        var validatorError = ValidatorKindOwnership.ValidateValidator(
            entity.ValueType, request.ValidatorKind, request.ValidatorParam, _l);
        if (validatorError is not null)
        {
            return validatorError;
        }

        // Wave 5 row 5.2: optional group re-assignment. FieldGroupId lives ONLY on
        // FieldDefinition, never on CustomField -- see CreateCustomFieldCommandHandler's
        // matching comment for the full "why". Resolved/validated here (before any
        // mutation, same as every other validation in this handler) but only actually
        // written onto the twin below, inside the `if (twin is not null)` mirror block.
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

            // Same cross-tenant posture as the ownership guard above: a field may only be
            // assigned into its OWN tenant's private group or a platform-owned
            // (TenantId == null) group inherited by every tenant.
            if (group.TenantId.HasValue && group.TenantId != entity.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.EntityTypeKey != entity.EntityTypeKey)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.groups.entityTypeMismatch"]);
            }

            resolvedFieldGroupId = group.Id;
        }

        // Wave 5 row 5.2 fix round 1 (I-2): the group assignment is written onto the
        // FieldDefinition twin below, never onto `entity` (CustomField has no such
        // column) -- so a field with no twin yet has nowhere to store an explicitly
        // supplied group. The pre-existing twin-absent skip is fine for every OTHER
        // field in this handler, because those are copied FROM `entity`, so silently
        // not mirroring them loses nothing the caller can observe (the CustomField
        // row itself still holds the authoritative value). FieldGroupId is different:
        // it is not stored anywhere on `entity`, so if the caller explicitly asked for
        // a group and no twin exists to hold it, staying silent and returning 204
        // would tell the caller "assigned" when nothing was actually persisted.
        // Checked here, before any mutation, so this fails the whole request cleanly
        // instead of the caller discovering the group never took on a later read.
        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is null && !string.IsNullOrEmpty(request.FieldGroupId))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict, _l["customFields.groups.fieldGroupRequiresDefinition"]);
        }

        // Tier 1 field-level security, ruling R6, the UPDATE half of the guard -- same
        // reasoning as CreateCustomFieldCommandHandler's, and it must sit on THIS path
        // too: guarding create alone would leave the identical unsavable-record
        // combination reachable simply by restricting the field first and marking it
        // required afterward, on an edit. Checked before any mutation below, so a
        // rejected request leaves the definition untouched.
        if (request.IsRequired)
        {
            var resource = _entityTypes.Get(entity.EntityTypeKey)?.PermissionResource;
            if (resource is not null)
            {
                var restrictedElsewhere = await _fieldRestrictions.GetFieldsRestrictedByAnyoneAsync(
                    resource, ct);
                if (restrictedElsewhere.Contains(entity.Key))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.requiredFieldIsRestricted", new { key = entity.Key }]);
                }
            }
        }

        entity.LabelEn = request.LabelEn;
        entity.LabelAr = request.LabelAr;
        entity.PlaceholderEn = request.PlaceholderEn;
        entity.PlaceholderAr = request.PlaceholderAr;
        entity.IsRequired = request.IsRequired;
        // Wave 2 Step 2.1 Task 10 (L1, carried forward from Task 9's review): this
        // persistence decision is a SEPARATE concern from the validation gate above
        // (already registry-driven since Task 9) -- both used to independently hardcode
        // `== CustomFieldValueType.Select`, which could silently diverge for a future
        // non-boolean options-owning type. Now both share the same registry-driven
        // SelectOptionsOwnership.OwnsOptions check.
        entity.Options = _registry.OwnsOptions(entity.ValueType) ? request.Options : null;
        // R4: coerce "" -> null server-side before persistence -- same
        // provider-parity reasoning as CreateCustomFieldCommandHandler.
        entity.ValidatorKind = request.ValidatorKind;
        entity.ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam) ? null : request.ValidatorParam;
        entity.SortOrder = request.SortOrder;
        entity.IsActive = request.IsActive;

        // Wave 1 Step 1.5 Part A (D25): mirror every edit above into the
        // FieldDefinition twin in the SAME SaveChangesAsync call. A field
        // that predates any backfill (no twin yet) is skipped silently for
        // every field copied FROM `entity` -- same convention Step 1.4's
        // delete-twin fix established. (`twin` was already fetched above, before
        // any mutation, so the FieldGroupId precondition could be checked first.)
        if (twin is not null)
        {
            twin.LabelEn = entity.LabelEn;
            twin.LabelAr = entity.LabelAr;
            twin.IsRequired = entity.IsRequired;
            twin.SortOrder = entity.SortOrder;
            twin.IsActive = entity.IsActive; // D27: own column, never mapped onto Status
            // Wave 5 row 5.2: full-replace semantics, same as every other field in this
            // mirror block -- a request with no FieldGroupId clears the assignment
            // (resolvedFieldGroupId is null), it does not leave the existing one alone.
            twin.FieldGroupId = resolvedFieldGroupId;
            _fieldDefinitions.Update(twin);

            var versions = await _fieldVersions.GetByDefinitionIdsAsync(new[] { twin.Id }, ct);
            var publishedVersion = versions
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();

            // No Published version on an already-existing twin shouldn't
            // happen (D7's backdated-Published convention stamps every
            // twin Published at creation) -- but if it ever does, mirror
            // only the definition-level fields above and skip the
            // version/options half rather than fail the whole request.
            if (publishedVersion is not null)
            {
                publishedVersion.PlaceholderEn = entity.PlaceholderEn;
                publishedVersion.PlaceholderAr = entity.PlaceholderAr;
                _fieldVersions.Update(publishedVersion);

                // Task-3 fix round (Finding 1): positional in-place reconcile,
                // NOT delete-then-reinsert. FieldOption is ISoftDeletable --
                // BaseDbContext.HandleAuditableEntities() turns a Deleted
                // entry into Modified + IsDeleted=true, so DeleteRange never
                // physically removes the row. The unique index on
                // (FieldVersionId, Key) has no HasFilter on any provider, so
                // a soft-deleted "opt-1" still occupies that key and a fresh
                // insert of "opt-1" throws a unique-constraint violation --
                // every edit of a twinned Select field with options would
                // 500. FieldOption.Key ("opt-{i+1}", minted positionally by
                // BuildOptions) is deterministic per version, so it's a
                // stable diff handle: match existing rows to the desired set
                // by Key, update matches in place (preserving their Id --
                // EntityFieldValue.ValueOptionId is a real FK to it, so a
                // no-op label edit must not orphan every stored Select
                // value), add only rows beyond the existing count, and
                // deactivate the tail surplus when the new count shrinks
                // (see fix-round-2 comment below for why deactivate, not
                // soft-delete).
                var existingOptions = await _fieldOptions.GetByVersionIdsAsync(new[] { publishedVersion.Id }, ct);
                // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
                // (SelectOptionsOwnership.OwnsOptions), replacing the hardcoded
                // `== CustomFieldValueType.Select` this gate used to compare directly.
                var desiredOptions = _registry.OwnsOptions(entity.ValueType)
                    ? FieldDefinitionBundleBuilder.BuildOptions(entity.Options, publishedVersion.Id, entity.TenantId)
                    : (IReadOnlyList<FieldOption>)Array.Empty<FieldOption>();

                var liveByKey = existingOptions.ToDictionary(o => o.Key, StringComparer.Ordinal);
                var toAdd = new List<FieldOption>();
                foreach (var desired in desiredOptions)
                {
                    if (liveByKey.TryGetValue(desired.Key, out var live))
                    {
                        live.LabelEn = desired.LabelEn;
                        live.LabelAr = desired.LabelAr;
                        live.SortOrder = desired.SortOrder;
                        live.Status = FieldOptionStatus.Active;
                        _fieldOptions.Update(live);
                    }
                    else
                    {
                        toAdd.Add(desired);
                    }
                }

                // Task-3 fix round 2 (residual bug): surplus rows are marked
                // Deactivated, never soft-deleted via DeleteRange. FieldOption
                // is ISoftDeletable -- DeleteRange only flips IsDeleted=true,
                // it never physically removes the row, so the row keeps
                // occupying its (FieldVersionId, Key) slot in the unfiltered
                // unique index while GetByVersionIdsAsync (which filters
                // !IsDeleted) stops returning it on the NEXT edit. If that
                // next edit reintroduces the same Key, the reconcile above
                // would treat it as brand-new and mint a fresh row for the
                // same (FieldVersionId, Key) the still-present soft-deleted
                // row already occupies -- DbUpdateException on SaveChangesAsync.
                // Deactivated (FieldOptionStatus doc comment: "invisible to
                // new records, preserved and still rendered on existing ones,
                // reactivatable") keeps the row live and visible to the next
                // edit's GetByVersionIdsAsync, so a reintroduced Key is found
                // by the ordinary match-and-update branch above (which already
                // sets Status = Active) instead of minting a duplicate. Actual
                // soft-delete (FieldOptionStatus.Deleted) is reserved for the
                // later-wave remap-or-blank admin workflow, not this path.
                var desiredKeys = desiredOptions.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
                var surplus = existingOptions.Where(o => !desiredKeys.Contains(o.Key)).ToList();
                foreach (var deactivated in surplus)
                {
                    deactivated.Status = FieldOptionStatus.Deactivated;
                    _fieldOptions.Update(deactivated);
                }
                if (toAdd.Count > 0)
                {
                    await _fieldOptions.AddRangeAsync(toAdd, ct);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
