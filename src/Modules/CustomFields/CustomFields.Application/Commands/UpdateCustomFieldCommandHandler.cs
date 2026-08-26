using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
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
    private readonly IFieldVisibilityRuleLoader _visibilityRules;
    private readonly ICustomFieldScopePolicy _scopePolicy;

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
        IFieldRestrictionQuery fieldRestrictions,
        IFieldVisibilityRuleLoader visibilityRules,
        ICustomFieldScopePolicy scopePolicy)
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
        _visibilityRules = visibilityRules;
        _scopePolicy = scopePolicy;
    }

    public async Task<Result> Handle(UpdateCustomFieldCommand request, CancellationToken ct)
    {
        // Defence in depth, and FIRST -- before the id is decrypted and before any read.
        //
        // The controller carries [PermissionRequired("custom-fields.update")], but every value read and
        // write handler in this module re-checks server-side and definition CRUD did not. That
        // asymmetry was surfaced by the P-7 authorization harness: any caller reaching this handler by
        // another route -- the mediator directly, a background job, a controller added later -- was
        // guarded by nothing but the tenant check, and "it is guarded elsewhere" is exactly the
        // assumption that produced the media-authorization gap this programme spent a package fixing.
        //
        // Ordered before the entity load deliberately. A caller without the permission must not cause a
        // database read, and must not be able to tell "you may not do this" from "no such field" by
        // which error comes back -- placing it after the load returns NotFound for a row that exists.
        if (!_currentUser.HasPermission("custom-fields.update"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.forbiddenUpdate"]);
        }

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

        // Scope/context ownership is non-oracular: callers may manage only their own tenant
        // definition, or platform-owned definitions from trusted platform SuperAdmin context.
        // A null tenant by itself is never platform authority.
        var scope = _scopePolicy.ResolveExistingScope(entity);
        if (!scope.CanManage)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var immutableScope = _scopePolicy.ValidateUpdateScope(
            entity, request.Scope, request.IsGlobal);
        if (immutableScope.IsFailure)
        {
            return immutableScope.Error;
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

        // Wave 4 follow-up: the per-definition reference target pin, through the ONE shared gate this
        // handler and CreateCustomFieldCommandHandler both call.
        //
        // READS entity.ValueType, NEVER A CLIENT-SUPPLIED ONE -- the same TRAP 3 the validator gate
        // immediately above records, and it bites harder here: UpdateCustomFieldCommand deliberately
        // carries no ValueType, so a client-supplied one would be a fiction, and a fiction saying
        // "EntityReference" would let a target pin be attached to a Text field, which the value path
        // would then never read or enforce.
        //
        // RE-VALIDATED ON EVERY UPDATE, not only when the pin changes. The registry is populated at
        // startup by whichever modules are deployed, so an entity type that was legal when the field
        // was pinned can stop being registered later; re-checking means an admin editing an unrelated
        // property is told the pin is now dangling instead of silently rewriting a stale one back.
        //
        // The result is the value to PERSIST (canonical registry casing, or null for unpinned), and it
        // is what gets assigned below -- never request.ReferenceTargetEntityTypeKey.
        var referenceTarget = _registry.NormalizeTargetEntityType(
            entity.ValueType, request.ReferenceTargetEntityTypeKey, _l);
        if (referenceTarget.IsFailure)
        {
            return referenceTarget.Error;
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

        // Draft lock. A draft is a snapshot taken at mint time (CreateFieldVersionDraftCommandHandler
        // clones the Published version); this handler writes onto the Published version directly
        // (below), never onto the draft. Before this guard, an edit made while a draft sat open would
        // land on the version about to be Deprecated and vanish the moment the draft published --
        // silently, with nothing telling the admin their edit was about to be discarded. Refused here,
        // before any mutation, rather than left to happen and merely documented: the product decision
        // (see FieldVersionHistoryDrawer's copy) is that concurrent edits during an open draft are
        // blocked outright, not silently lost.
        //
        // Requires BOTH a Draft and a Published version to be present, not just a Draft. A definition
        // that predates any backfill, or one whose only version is still a Draft, has no Published
        // version for this handler to mirror onto at all (see the `publishedVersion is not null` guard
        // below) -- nothing is at risk there, and refusing would block a legitimate edit for no reason.
        if (twin is not null)
        {
            var versionsForLock = await _fieldVersions.GetByDefinitionIdsAsync([twin.Id], ct);
            if (versionsForLock.Any(v => v.Status == FieldVersionStatus.Draft)
                && versionsForLock.Any(v => v.Status == FieldVersionStatus.Published))
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict, _l["customFields.versions.editBlockedByOpenDraft"]);
            }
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
        // ── Wave 5 row 5.3 reverse guards (rulings R6 direction 2, and R15) ─────────────────────
        //
        // Both directions of an invariant have to be guarded or the invariant is bypassable by ordering
        // the edits -- which is exactly what Tier 1's ruling R6 comment says about its own pair. Slice 5
        // refuses creating a rule that conflicts with a field's flags; these refuse changing the flags
        // to conflict with an existing rule.
        //
        // Loaded once, and only when one of the two flags is actually moving in the dangerous direction:
        // an edit that leaves IsRequired false and IsActive true costs no rule query at all.
        var becomingRequired = request.IsRequired && !entity.IsRequired;
        var becomingInactive = !request.IsActive && entity.IsActive;
        if (becomingRequired || becomingInactive)
        {
            var siblings = await _repository.GetActiveByEntityTypeAsync(entity.EntityTypeKey, ct);
            var rules = await _visibilityRules.LoadAsync(siblings, null, ct);

            // R6, the reverse half. A required field that a rule can hide is a record the save path
            // demands a value for and the client cannot supply -- permanently unsavable. Slice 5 refuses
            // the rule-first order; this refuses the flag-first order.
            if (becomingRequired
                && rules.Any(r => string.Equals(
                    r.TargetFieldKey, entity.Key, StringComparison.OrdinalIgnoreCase)))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.visibilityRules.cannotRequireRuledField", new { key = entity.Key }]);
            }

            // R15, and this was the gap in the original analysis. Deactivating a field removes it from
            // the definition set on BOTH the read and write paths, so a rule whose OPERAND is
            // deactivated can no longer resolve a value -- and an unresolvable operand never satisfies a
            // comparison, which silently hides every field depending on it.
            //
            // Deactivation is a one-flag, reversible, everyday admin action -- far likelier than
            // deletion, and the tolerant behaviour is invisible until a user reports a missing field
            // with no way to connect it to a checkbox someone toggled. So it is refused, naming the
            // dependent fields.
            if (becomingInactive)
            {
                var dependents = rules
                    .Where(r => FieldVisibilityExpression.TryParse(r.ExpressionJson, out var expression, out _)
                        && string.Equals(
                            expression!.VisibleWhen.FieldKey, entity.Key, StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.TargetFieldKey)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (dependents.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.visibilityRules.operandStillInUse",
                            new { key = entity.Key, fields = string.Join(", ", dependents) }]);
                }
            }
        }

        entity.IsRequired = request.IsRequired;
        // Wave 2 Step 2.1 Task 10 (L1, carried forward from Task 9's review): this
        // persistence decision is a SEPARATE concern from the validation gate above
        // (already registry-driven since Task 9) -- both used to independently hardcode
        // `== CustomFieldValueType.Select`, which could silently diverge for a future
        // non-boolean options-owning type. Now both share the same registry-driven
        // SelectOptionsOwnership.OwnsOptions check.
        entity.Options = _registry.OwnsOptions(entity.ValueType) ? request.Options : null;
        entity.OptionsAr = _registry.OwnsOptions(entity.ValueType) ? request.OptionsAr : null;
        // R4: coerce "" -> null server-side before persistence -- same
        // provider-parity reasoning as CreateCustomFieldCommandHandler.
        entity.ValidatorKind = request.ValidatorKind;
        entity.ValidatorParam = string.IsNullOrWhiteSpace(request.ValidatorParam) ? null : request.ValidatorParam;
        // The GATE's output, never the raw request value -- see the gate call above. FULL-REPLACE, like
        // every other property in this block: an admin who submits no pin has UNPINNED the field, which
        // is a legal state and a deliberate one. That is precisely why CustomFieldResponse returns the
        // current pin -- an edit form that could not read it back would unpin the field on every
        // unrelated save.
        //
        // RE-POINTING IS DELIBERATELY NOT REFUSED even when the field already holds values. Each stored
        // row keeps its own ValueTargetEntityTypeKey, so nothing already written becomes wrong or
        // unreadable; the new pin constrains the NEXT write only. Refusing here would mean an admin
        // could never correct a mis-pinned field without first deleting real data -- and the check that
        // would have to justify it (are all existing values already of the new type) is a scan this
        // handler has no reason to run for a constraint that is forward-looking by design.
        entity.ReferenceTargetEntityTypeKey = referenceTarget.Value;
        entity.SortOrder = request.SortOrder;
        // Wave 6 ruling R10. Mirrored onto the twin in the block below, like every other definition
        // property -- a classification that applied only to the live row and not to its twin would
        // make the exporter's answer depend on which table it happened to read.
        entity.Sensitivity = request.Sensitivity;
        entity.IsExportable = request.IsExportable;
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
            twin.Sensitivity = entity.Sensitivity;
            twin.IsExportable = entity.IsExportable;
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
                    ? FieldDefinitionBundleBuilder.BuildOptions(entity.Options, publishedVersion.Id, entity.TenantId, entity.OptionsAr)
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
