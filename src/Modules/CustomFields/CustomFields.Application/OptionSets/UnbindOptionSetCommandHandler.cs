using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="UnbindOptionSetCommand"/> (P-4).
///
/// <para>
/// <b>Clears the binding and writes nothing else.</b> Every option row stays exactly as it is,
/// provenance included. Deactivating the set-owned rows would silently empty the field's picker while
/// every stored value remains perfectly valid; adopting them instead -- clearing
/// <c>OptionSetItemId</c> so they become hand-authored -- would make a later rebind collide with
/// itself on every key, turning a reversible administrative choice into a one-way door. Leaving them
/// is the only behaviour that neither loses data nor blocks a rebind.
/// </para>
///
/// <para>
/// Nothing drifts in the meantime: materialisation only ever happens when a bind or rebind command is
/// issued, so an unbound field's options simply stop being reconciled against anything.
/// </para>
/// </summary>
public sealed class UnbindOptionSetCommandHandler
    : IRequestHandler<UnbindOptionSetCommand, Result<OptionSetBindingResult>>
{
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UnbindOptionSetCommandHandler(
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<OptionSetBindingResult>> Handle(
        UnbindOptionSetCommand request,
        CancellationToken ct
    )
    {
        var decrypted = _enc.TryDecrypt(request.FieldVersionId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l[
                    "entity.invalidId",
                    new { entity = _l.Entity(OptionSetRefusals.FieldVersionEntity) }
                ]
            );
        }

        var fieldVersion = await _fieldVersions.GetByIdAsync(decrypted.Value, ct);
        if (fieldVersion is null || fieldVersion.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.FieldVersionEntity)
            );
        }

        // A tenant principal unbinds only its OWN fields.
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

        if (!fieldVersion.OptionSetVersionId.HasValue)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.optionSets.notBound"]
            );
        }

        // Draft lock, same narrow shape as OptionSetBindingApplier's: unbinding a DRAFT field version
        // is safe (nothing live changes until publish); unbinding the PUBLISHED one while a draft
        // sibling is open would be silently discarded the moment that draft publishes.
        if (fieldVersion.Status == CustomFields.Domain.Enums.FieldVersionStatus.Published)
        {
            var siblings = await _fieldVersions.GetByDefinitionIdsAsync(
                [fieldVersion.FieldDefinitionId],
                ct
            );
            if (siblings.Any(v => v.Status == CustomFields.Domain.Enums.FieldVersionStatus.Draft))
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["customFields.versions.editBlockedByOpenDraft"]
                );
            }
        }

        var existing = await _fieldOptions.GetByVersionIdsAsync([fieldVersion.Id], ct);
        var setOwned = existing.Count(o => o.OptionSetItemId is not null);
        var local = existing.Count - setOwned;

        fieldVersion.OptionSetVersionId = null;
        fieldVersion.ConcurrencyStamp = Guid.NewGuid();
        _fieldVersions.Update(fieldVersion);

        await _uow.SaveChangesAsync(ct);

        // Every previously set-owned row is reported as Untouched, because that is literally what
        // happened to it -- the counts say "nothing was written to your options", which is the fact an
        // admin needs to know after unbinding.
        return new OptionSetBindingResult(0, 0, 0, setOwned, local);
    }
}
