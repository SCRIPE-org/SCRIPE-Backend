using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="GetOptionSetByIdQuery"/> (P-4) -- one set with its whole version chain.
/// </summary>
public sealed class GetOptionSetByIdQueryHandler
    : IRequestHandler<GetOptionSetByIdQuery, Result<OptionSetDetailResponse>>
{
    private readonly IOptionSetRepository _sets;
    private readonly IOptionSetVersionRepository _versions;
    private readonly IOptionSetItemRepository _items;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetOptionSetByIdQueryHandler(
        IOptionSetRepository sets,
        IOptionSetVersionRepository versions,
        IOptionSetItemRepository items,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _sets = sets;
        _versions = versions;
        _items = items;
        _enc = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<OptionSetDetailResponse>> Handle(
        GetOptionSetByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _enc.TryDecrypt(request.Id);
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

        // A platform set (TenantId == null) is readable by every tenant -- that is what inheritance
        // means -- but another tenant's set is not, even on a read.
        if (_currentUser.TenantId.HasValue)
        {
            if (set.TenantId is not null && set.TenantId != _currentUser.TenantId)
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

        var versions = await _versions.GetBySetIdAsync(set.Id, ct);
        var items = await _items.GetByVersionIdsAsync(versions.Select(v => v.Id).ToList(), ct);
        var counts = items
            .GroupBy(i => i.OptionSetVersionId)
            .ToDictionary(g => g.Key, g => g.Count());

        var published = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        var setResponse = new OptionSetResponse(
            _enc.Encrypt(set.Id),
            set.StableKey,
            set.LabelEn,
            set.LabelAr,
            set.Description,
            set.IsSystemManaged,
            set.TenantId is null,
            versions.Count,
            published is null ? null : _enc.Encrypt(published.Id),
            published?.VersionNumber
        );

        var versionResponses = versions
            .Select(v => new OptionSetVersionSummaryResponse(
                _enc.Encrypt(v.Id),
                v.VersionNumber,
                v.Status,
                v.PublishedAtUtc,
                counts.GetValueOrDefault(v.Id)
            ))
            .ToList();

        return new OptionSetDetailResponse(setResponse, versionResponses);
    }
}
