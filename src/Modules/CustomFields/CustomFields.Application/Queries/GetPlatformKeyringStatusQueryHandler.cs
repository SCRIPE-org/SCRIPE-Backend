using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Query handler returning global platform keyring status and active version metadata.
/// </summary>
public sealed class GetPlatformKeyringStatusQueryHandler
    : IRequestHandler<GetPlatformKeyringStatusQuery, Result<PlatformKeyStatusDto>>
{
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetPlatformKeyringStatusQueryHandler(
        IKeyManagementProvider keyProvider,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _keyProvider = keyProvider;
        _currentUser = currentUser;
        _l = localizer;
    }

    public Task<Result<PlatformKeyStatusDto>> Handle(
        GetPlatformKeyringStatusQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Task.FromResult<Result<PlatformKeyStatusDto>>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["customFields.platformKeyringSuperAdminOnly", "SuperAdmin access required."]
                )
            );
        }

        var activeKeyId = (uint)_keyProvider.GetActiveKeyId();
        var minDecryptionVersion = (uint)_keyProvider.GetMinDecryptionVersion();
        var catalog = _keyProvider.GetKeyCatalog();

        var items = catalog
            .Select(k => new PlatformKeyItemDto(
                KeyId: (uint)k.Key,
                IsActive: (uint)k.Key == activeKeyId,
                CanDecrypt: (uint)k.Key >= minDecryptionVersion
            ))
            .ToList();

        var dto = new PlatformKeyStatusDto(
            ActiveKeyId: activeKeyId,
            MinDecryptionVersion: minDecryptionVersion,
            Keys: items
        );

        return Task.FromResult<Result<PlatformKeyStatusDto>>(dto);
    }
}
