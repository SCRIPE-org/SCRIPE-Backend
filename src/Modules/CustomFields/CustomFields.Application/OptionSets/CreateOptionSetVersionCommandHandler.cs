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
/// Handler for <see cref="CreateOptionSetVersionCommand"/> (P-4).
///
/// <para>
/// Always creates the version as Draft. Creating straight into Published would bypass
/// <c>PublishOptionSetVersionCommandHandler</c>, which is the only place the "exactly one Published
/// per set" invariant is enforced -- there is no database constraint behind it, same as
/// <c>FieldVersion</c>.
/// </para>
/// </summary>
public sealed class CreateOptionSetVersionCommandHandler
    : IRequestHandler<CreateOptionSetVersionCommand, Result<string>>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IOptionSetItemRepository _items;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateOptionSetVersionCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateOptionSetVersionCommand request,
        CancellationToken ct
    )
    {
        var decrypted = _enc.TryDecrypt(request.OptionSetId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity(OptionSetRefusals.SetEntity) }]
            );
        }

        var set = await _sets.GetByIdAsync(decrypted.Value, ct);
        if (set is null || set.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        // Ownership guard -- same shape as UpdateOptionSetCommandHandler's.
        if (_currentUser.TenantId.HasValue)
        {
            if (set.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSetRefusals.SetEntity)
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound(OptionSetRefusals.SetEntity));
        }

        // Adding a version IS editing the set: it is how a set's contents change. So a
        // system-managed set refuses this path too, not only the metadata edit.
        if (set.IsSystemManaged)
        {
            return OptionSetRefusals.SystemManaged(set, _l);
        }

        var invalid = OptionSetItemValidation.Validate(request.Items, _l);
        if (invalid is not null)
        {
            return invalid;
        }

        // Max INCLUDING soft-deleted versions: the (OptionSetId, VersionNumber) unique index has no
        // filter, so reissuing a soft-deleted version's number fails at SaveChanges -- and version
        // numbers are quoted to admins, so two item lists must never answer to the same one.
        var nextNumber = await _versions.GetMaxVersionNumberAsync(set.Id, ct) + 1;

        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            // Denormalized from the parent set, never from the caller: a Super Admin creating a
            // version of a tenant's set must produce that tenant's rows, not platform rows.
            TenantId = set.TenantId,
            OptionSetId = set.Id,
            VersionNumber = nextNumber,
            Status = FieldVersionStatus.Draft,
            ConcurrencyStamp = Guid.NewGuid(),
        };

        await _versions.AddAsync(version, ct);

        var rows = request
            .Items.Select(i => new OptionSetItem
            {
                Id = Guid.NewGuid(),
                TenantId = set.TenantId,
                OptionSetVersionId = version.Id,
                Key = i.Key.Trim(),
                LabelEn = i.LabelEn,
                LabelAr = i.LabelAr,
                Color = i.Color,
                IconKey = i.IconKey,
                SortOrder = i.SortOrder,
                Status = i.Status,
                ConcurrencyStamp = Guid.NewGuid(),
            })
            .ToList();

        await _items.AddRangeAsync(rows, ct);
        await _uow.SaveChangesAsync(ct);

        return _enc.Encrypt(version.Id);
    }
}
