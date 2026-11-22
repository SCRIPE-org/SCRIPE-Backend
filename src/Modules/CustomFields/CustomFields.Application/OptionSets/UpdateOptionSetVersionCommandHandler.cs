using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="UpdateOptionSetVersionCommand"/> (P-4) -- replaces a DRAFT version's item
/// list, and refuses for every other status.
///
/// <para>
/// <b>Rows are reconciled by key, not deleted and re-inserted.</b> The
/// <c>(OptionSetVersionId, Key)</c> unique index has no soft-delete filter, so a row removed by one
/// edit still occupies its key: deleting "u18" and adding it back in a later edit would insert a
/// second row with the same key and fail at SaveChanges. So a removed key is soft-deleted, and an
/// added key that finds a soft-deleted row of the same name resurrects it instead of inserting.
/// </para>
///
/// <para>
/// Destructive editing is safe here and only here. Nothing can bind to a Draft --
/// <c>BindOptionSetCommandHandler</c> requires Published -- so no field's options and no stored value
/// depend on these rows yet.
/// </para>
/// </summary>
public sealed class UpdateOptionSetVersionCommandHandler
    : IRequestHandler<UpdateOptionSetVersionCommand, Result>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IOptionSetItemRepository _items;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateOptionSetVersionCommandHandler(
        IOptionSetRepository sets,
        IOptionSetVersionRepository versions,
        IOptionSetItemRepository items,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _sets = sets;
        _versions = versions;
        _items = items;
        _enc = idEncryption;
        _uow = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateOptionSetVersionCommand request, CancellationToken ct)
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

        // Ownership guard on the VERSION's own denormalized tenant, before the parent set is read --
        // so a tenant cannot use another tenant's version id to discover which set it belongs to.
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

        // Editing a version's items IS editing the set's contents.
        if (set.IsSystemManaged)
        {
            return OptionSetRefusals.SystemManaged(set, _l);
        }

        if (version.Status != FieldVersionStatus.Draft)
        {
            // A Published version is what stored values were captured against; editing it changes
            // retroactively what those values mean, with no record that it happened. Create a new
            // version instead -- that is the whole reason a version chain exists.
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l[
                    "customFields.optionSets.versionNotDraft",
                    new { status = version.Status.ToString() }
                ]
            );
        }

        var invalid = OptionSetItemValidation.Validate(request.Items, _l);
        if (invalid is not null)
        {
            return invalid;
        }

        // INCLUDING soft-deleted, and tracked -- see the class doc for why the deleted rows have to be
        // visible here.
        var existing = await _items.GetByVersionIdIncludingDeletedAsync(version.Id, ct);
        var byKey = existing
            .GroupBy(i => i.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var submittedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toAdd = new List<OptionSetItem>();

        foreach (var input in request.Items)
        {
            var key = input.Key.Trim();
            submittedKeys.Add(key);

            if (byKey.TryGetValue(key, out var row))
            {
                // Resurrect rather than insert. The unique index counts the soft-deleted row, so an
                // insert here would be refused by the database.
                row.IsDeleted = false;
                row.DeletedAt = null;
                row.DeletedBy = null;

                row.Key = key;
                row.LabelEn = input.LabelEn;
                row.LabelAr = input.LabelAr;
                row.Color = input.Color;
                row.IconKey = input.IconKey;
                row.SortOrder = input.SortOrder;
                row.Status = input.Status;
                // Read tracked, so rotating the token is safe -- EF still holds the loaded value as
                // the concurrency check's original.
                row.ConcurrencyStamp = Guid.NewGuid();

                _items.Update(row);
                continue;
            }

            toAdd.Add(
                new OptionSetItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = set.TenantId,
                    OptionSetVersionId = version.Id,
                    Key = key,
                    LabelEn = input.LabelEn,
                    LabelAr = input.LabelAr,
                    Color = input.Color,
                    IconKey = input.IconKey,
                    SortOrder = input.SortOrder,
                    Status = input.Status,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
        }

        foreach (var row in existing)
        {
            if (!row.IsDeleted && !submittedKeys.Contains(row.Key))
            {
                _items.Delete(row);
            }
        }

        if (toAdd.Count > 0)
        {
            await _items.AddRangeAsync(toAdd, ct);
        }

        version.ConcurrencyStamp = Guid.NewGuid();
        _versions.Update(version);

        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
