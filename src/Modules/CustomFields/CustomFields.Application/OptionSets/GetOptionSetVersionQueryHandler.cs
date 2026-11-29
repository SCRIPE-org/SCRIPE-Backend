using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="GetOptionSetVersionQuery"/> (P-4) -- one version with its full item list.
/// This is what an admin reads before deciding to bind a field to it.
/// </summary>
public sealed class GetOptionSetVersionQueryHandler
    : IRequestHandler<GetOptionSetVersionQuery, Result<OptionSetVersionResponse>>
{
    private readonly IOptionSetVersionRepository _versions;
    private readonly IOptionSetItemRepository _items;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetOptionSetVersionQueryHandler(
        IOptionSetVersionRepository versions,
        IOptionSetItemRepository items,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _versions = versions;
        _items = items;
        _enc = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<OptionSetVersionResponse>> Handle(
        GetOptionSetVersionQuery request,
        CancellationToken ct
    )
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

        // Platform versions are readable by every tenant; another tenant's are not.
        if (_currentUser.TenantId.HasValue)
        {
            if (version.TenantId is not null && version.TenantId != _currentUser.TenantId)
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

        var items = await _items.GetByVersionIdAsync(version.Id, ct);

        return new OptionSetVersionResponse(
            _enc.Encrypt(version.Id),
            _enc.Encrypt(version.OptionSetId),
            version.VersionNumber,
            version.Status,
            version.PublishedAtUtc,
            items
                .Select(i => new OptionSetItemResponse(
                    _enc.Encrypt(i.Id),
                    i.Key,
                    i.LabelEn,
                    i.LabelAr,
                    i.Color,
                    i.IconKey,
                    i.SortOrder,
                    i.Status
                ))
                .ToList()
        );
    }
}
