using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// The one place a binding is actually applied (P-4). Shared by
/// <see cref="BindOptionSetCommandHandler"/> and <see cref="RebindOptionSetCommandHandler"/>, which
/// differ only in whether a binding is expected to exist already.
///
/// <para>
/// Shared rather than duplicated because the two paths must reconcile identically. Two copies of the
/// collision check, the Published check and the plan application would eventually disagree, and the
/// disagreement would show up as a rebind quietly doing something a bind refuses.
/// </para>
///
/// <para>
/// <b>WHICH FieldVersion this binds.</b> Exactly the one whose id the caller passes -- no status is
/// required of it and none is inferred. That matters now that field versions have a Draft/Publish
/// lifecycle of their own: binding a DRAFT field version changes nothing an end user can see until
/// that draft is published, whereas binding the PUBLISHED one rewrites live schema immediately (in
/// place, preserving every <c>FieldOption.Id</c>, so stored <c>ValueOptionId</c> references keep
/// resolving). Callers that want the safe path bind the draft and publish it; callers that want the
/// change live now bind the published version deliberately. This class does not choose for them,
/// because guessing would silently make one of those two intentions impossible.
/// </para>
///
/// <para>
/// <b>The option-set side, by contrast, must be Published.</b> A Draft set version is documented as
/// safe to edit destructively, so binding a field to one would let a later edit of that draft change
/// what already-materialised options mean.
/// </para>
/// </summary>
public sealed class OptionSetBindingApplier
{
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _setVersions;
    private readonly IOptionSetItemRepository _items;
    private readonly ICustomFieldRepository _customFields;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public OptionSetBindingApplier(
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IOptionSetRepository sets,
        IOptionSetVersionRepository setVersions,
        IOptionSetItemRepository items,
        ICustomFieldRepository customFields,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _sets = sets;
        _setVersions = setVersions;
        _items = items;
        _customFields = customFields;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Applies a binding.
    /// </summary>
    /// <param name="fieldVersionId">Encrypted id of the field version receiving the options.</param>
    /// <param name="optionSetVersionId">Encrypted id of the published set version to bind.</param>
    /// <param name="expectAlreadyBound">
    /// False for a first bind (refuses if a binding already exists), true for a rebind (refuses if one
    /// does not). Rebinding is a separately-named command precisely because it is the operation that
    /// can deactivate options a tenant is already using; it must not be reachable by re-sending a bind.
    /// </param>
    public async Task<Result<OptionSetBindingResult>> ApplyAsync(
        string fieldVersionId,
        string optionSetVersionId,
        bool expectAlreadyBound,
        CancellationToken ct
    )
    {
        var fieldVersionKey = _enc.TryDecrypt(fieldVersionId);
        if (fieldVersionKey is null || fieldVersionKey == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l[
                    "entity.invalidId",
                    new { entity = _l.Entity(OptionSetRefusals.FieldVersionEntity) }
                ]
            );
        }

        var setVersionKey = _enc.TryDecrypt(optionSetVersionId);
        if (setVersionKey is null || setVersionKey == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity(OptionSetRefusals.VersionEntity) }]
            );
        }

        // Tracked read: the binding column and the concurrency stamp are both written below, and a
        // detached row re-attached with Update() would send its new stamp as the check's original
        // value and defeat the token.
        var fieldVersion = await _fieldVersions.GetByIdAsync(fieldVersionKey.Value, ct);
        if (fieldVersion is null || fieldVersion.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.FieldVersionEntity)
            );
        }

        // A tenant principal binds only its OWN fields. NotFound, not Forbidden, so existence is not
        // leaked -- same shape as every other ownership guard in this module.
        if (_currentUser.TenantId.HasValue)
        {
            if (fieldVersion.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSetRefusals.FieldVersionEntity)
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.FieldVersionEntity)
            );
        }

        // Draft lock -- narrower than the one on field/rule edits, because binding a DRAFT field
        // version is the documented SAFE path (see this class's own header: "bind the draft and
        // publish it"). What's refused is binding the PUBLISHED version while a draft sibling is also
        // open: that write lands on the version about to be Deprecated and is silently discarded the
        // moment the draft publishes, the same failure mode as a plain field edit during an open draft.
        if (fieldVersion.Status == FieldVersionStatus.Published)
        {
            var siblings = await _fieldVersions.GetByDefinitionIdsAsync(
                [fieldVersion.FieldDefinitionId],
                ct
            );
            if (siblings.Any(v => v.Status == FieldVersionStatus.Draft))
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["customFields.versions.editBlockedByOpenDraft"]
                );
            }
        }

        var alreadyBound = fieldVersion.OptionSetVersionId.HasValue;
        if (!expectAlreadyBound && alreadyBound)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.optionSets.alreadyBound"]
            );
        }

        if (expectAlreadyBound && !alreadyBound)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.optionSets.notBound"]
            );
        }

        var setVersion = await _setVersions.GetByIdAsync(setVersionKey.Value, ct);
        if (setVersion is null || setVersion.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.VersionEntity)
            );
        }

        var set = await _sets.GetByIdAsync(setVersion.OptionSetId, ct);
        if (set is null || set.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        // A platform set version is bindable by every tenant -- that is the point of a platform set --
        // but another tenant's is not. Defence in depth: the ambient tenant filter already excludes it,
        // and this states the rule where a reader of the handler can see it.
        if (_currentUser.TenantId.HasValue)
        {
            if (setVersion.TenantId is not null && setVersion.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSetRefusals.VersionEntity)
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.VersionEntity)
            );
        }

        if (setVersion.Status != FieldVersionStatus.Published)
        {
            // Draft is documented as safe to edit destructively, so a field bound to one could have
            // its materialised options' meaning changed by a later draft edit. Deprecated and Archived
            // are lists something has already moved on from.
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l[
                    "customFields.optionSets.versionNotPublished",
                    new { status = setVersion.Status.ToString() }
                ]
            );
        }

        var items = await _items.GetByVersionIdAsync(setVersion.Id, ct);
        if (items.Count == 0)
        {
            // Not a harmless no-op: an empty item list would deactivate every set-owned option this
            // field currently shows.
            return Error.Validation(
                ErrorCodes.Required,
                _l["customFields.optionSets.itemsRequired"]
            );
        }

        var existing = await _fieldOptions.GetByVersionIdsAsync([fieldVersion.Id], ct);

        // ── COLLISIONS FIRST, before anything is planned or written. ─────────────────────────────
        // A materialised row takes its Key straight from the source item, so a hand-authored option of
        // the same name is a real conflict. Prefixing to carve out a namespace is not available (both
        // Key columns cap at 100 characters, so a prefix would truncate long keys and manufacture the
        // collisions it was meant to prevent) and positional keys would let a rebind relabel a row in
        // place while ValueOptionId kept resolving. So the admin renames their own option -- a decision
        // only they can make -- and the refusal names exactly which keys to rename. Silently
        // overwriting a hand-authored option is never an option.
        var collisions = OptionSetMaterialiser.FindLocalKeyCollisions(existing, items);
        if (collisions.Count > 0)
        {
            return Error.Conflict(
                ErrorCodes.Unique,
                _l[
                    "customFields.optionSets.localKeyCollision",
                    new { keys = string.Join(", ", collisions) }
                ]
            );
        }

        // Tenant comes from the BINDING FIELD, never from the set. A platform set bound by a tenant's
        // field materialises into that tenant's rows -- which is the whole mechanism by which copying
        // keeps tenants isolated.
        var plan = OptionSetMaterialiser.Plan(
            existing,
            items,
            fieldVersion.Id,
            fieldVersion.TenantId
        );

        if (plan.ToInsert.Count > 0)
        {
            await _fieldOptions.AddRangeAsync(plan.ToInsert, ct);
        }

        // ToUpdate and ToDeactivate were read no-tracking, so Update() re-attaches them as Modified.
        // Their ConcurrencyStamp is deliberately NOT rotated: for a detached row EF uses the current
        // value as the check's original, so a rotated stamp would appear on both sides of the
        // comparison and the token would stop protecting anything.
        if (plan.ToUpdate.Count > 0)
        {
            _fieldOptions.UpdateRange(plan.ToUpdate);
        }

        if (plan.ToDeactivate.Count > 0)
        {
            _fieldOptions.UpdateRange(plan.ToDeactivate);
        }

        fieldVersion.OptionSetVersionId = setVersion.Id;
        fieldVersion.ConcurrencyStamp = Guid.NewGuid();
        _fieldVersions.Update(fieldVersion);

        // ── Keep CustomField.Options/OptionsAr in sync with the FieldOption rows just written. ──
        //
        // Ruling D18 (GetEntityCustomFieldValuesQueryHandler) is explicit and, on its own terms,
        // correct: the value-entry picker and SelectValueTypeHandler.Validate both read
        // CustomField.Options exclusively, NEVER FieldOption, because FieldOption "goes stale on any
        // post-creation Options edit". That rule assumes every FieldOption write is paired with an
        // Options-string write -- which is true everywhere else (UpdateCustomFieldCommandHandler sets
        // entity.Options first, then REBUILDS FieldOption from it). This was the one write path that
        // broke the pairing from the other direction: it wrote FieldOption directly and left Options
        // untouched. Two consequences, both real: a value from the newly-bound set failed Validate
        // (D18's own picker never even offered it), and the FieldOption rows this bind just wrote were
        // one UpdateCustomFieldCommandHandler save away from being silently rebuilt back to whatever
        // Options still said -- discarding the bind's effect without an error.
        //
        // Fixed by restoring the pairing here rather than by exempting this path from D18: Options
        // becomes the union of untouched hand-authored labels and the (post-materialisation) set-owned
        // labels, in the same newline-delimited, position-paired shape CustomFieldOptionsParser and
        // UpdateCustomFieldCommandHandler already use everywhere else.
        var definition = await _customFields.GetByIdIgnoringTenantAsync(
            fieldVersion.FieldDefinitionId,
            ct
        );
        if (definition is not null)
        {
            var deactivatedIds = plan.ToDeactivate.Select(o => o.Id).ToHashSet();
            var activeAfterBind = existing
                .Where(o =>
                    !deactivatedIds.Contains(o.Id) && o.Status != FieldOptionStatus.Deactivated
                )
                .Concat(plan.ToInsert)
                .OrderBy(o => o.SortOrder)
                .ThenBy(o => o.Key, StringComparer.Ordinal)
                .ToList();

            definition.Options = string.Join('\n', activeAfterBind.Select(o => o.LabelEn));
            definition.OptionsAr = string.Join(
                '\n',
                activeAfterBind.Select(o => o.LabelAr ?? string.Empty)
            );
            _customFields.Update(definition);
        }

        await _uow.SaveChangesAsync(ct);

        return new OptionSetBindingResult(
            plan.ToInsert.Count,
            plan.ToUpdate.Count,
            plan.ToDeactivate.Count,
            plan.Untouched.Count,
            plan.PreservedLocalCount
        );
    }
}
