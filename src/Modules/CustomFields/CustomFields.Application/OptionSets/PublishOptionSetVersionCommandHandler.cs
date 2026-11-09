using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="PublishOptionSetVersionCommand"/> (P-4).
///
/// <para>
/// <b>"Exactly one Published per set" is enforced HERE, procedurally, and nowhere else.</b> There is
/// no database constraint behind it -- the same choice <c>FieldVersionStatus</c> documents for
/// FieldVersion and <c>PlanVersionStatus</c> for TenantPlanVersion. This handler follows
/// Entitlements' <c>PublishTenantPlanCommandHandler</c>: demote whatever is currently Published
/// first, then promote the new row, both in ONE SaveChangesAsync so no window exists in which a set
/// has two Published versions or none.
/// </para>
///
/// <para>
/// The incumbent is demoted to <c>Deprecated</c>, not <c>Archived</c>. Deprecated means "superseded,
/// but values captured under it remain valid and readable" -- and field versions bound to it are
/// still bound, so its item list must stay interpretable. Archiving it would claim the opposite.
/// (Entitlements archives instead, because a plan version nobody is subscribed to has no readers;
/// an option-set version has readers by construction.)
/// </para>
///
/// <para>
/// <b>Publishing moves NOTHING that is already bound.</b> No FieldVersion is touched by this handler.
/// A field bound to v1 stays on v1 until an admin explicitly rebinds it -- auto-following the newest
/// version would retroactively change what already-stored values mean, which is the exact failure the
/// version chain exists to prevent.
/// </para>
/// </summary>
public sealed class PublishOptionSetVersionCommandHandler
    : IRequestHandler<PublishOptionSetVersionCommand, Result>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IOptionSetItemRepository _items;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;

    public PublishOptionSetVersionCommandHandler(
        IOptionSetRepository sets,
        IOptionSetVersionRepository versions,
        IOptionSetItemRepository items,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILocalizer localizer
    )
    {
        _sets = sets;
        _versions = versions;
        _items = items;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _clock = clock;
        _l = localizer;
    }

    public async Task<Result> Handle(PublishOptionSetVersionCommand request, CancellationToken ct)
    {
        var decrypted = _enc.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity(OptionSetRefusals.VersionEntity) }]
            );
        }

        var version = await _versions.GetByIdAsync(decrypted.Value, ct);
        if (version is null || version.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l.NotFound(OptionSetRefusals.VersionEntity)
            );
        }

        // Ownership guard on the version's own denormalized tenant, same shape as the draft-edit path.
        if (_currentUser.TenantId.HasValue)
        {
            if (version.TenantId != _currentUser.TenantId)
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

        var set = await _sets.GetByIdAsync(version.OptionSetId, ct);
        if (set is null || set.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        // Publishing changes which item list every future bind resolves to, so it is an edit of the
        // set's contents and a system-managed set refuses it like any other.
        if (set.IsSystemManaged)
        {
            return OptionSetRefusals.SystemManaged(set, _l);
        }

        if (version.Status != FieldVersionStatus.Draft)
        {
            // Only a Draft can be promoted. Re-publishing a Published version is a no-op dressed as an
            // action, and promoting a Deprecated or Archived one would resurrect an item list that
            // something already moved on from.
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l[
                    "customFields.optionSets.versionNotDraft",
                    new { status = version.Status.ToString() }
                ]
            );
        }

        // A version with no items must not become the set's published list: binding a field to it
        // would deactivate every set-owned option that field shows.
        var itemCount = (await _items.GetByVersionIdAsync(version.Id, ct)).Count;
        if (itemCount == 0)
        {
            return Error.Validation(
                ErrorCodes.Required,
                _l["customFields.optionSets.itemsRequired"]
            );
        }

        // ── The invariant. Demote every incumbent, then promote, in one save. ────────────────────
        // A list, not a single row: if the invariant has ever been broken, the handler that exists to
        // restore it must be able to see every offender rather than fix one and leave the rest.
        var incumbents = await _versions.GetPublishedBySetIdAsync(set.Id, ct);
        foreach (var incumbent in incumbents)
        {
            if (incumbent.Id == version.Id)
            {
                continue;
            }

            incumbent.Status = FieldVersionStatus.Deprecated;
            _versions.Update(incumbent);
        }

        version.Status = FieldVersionStatus.Published;
        version.PublishedAtUtc = _clock.UtcNow;
        version.PublishedBy = _currentUser.Id;
        version.ConcurrencyStamp = Guid.NewGuid();
        _versions.Update(version);

        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
