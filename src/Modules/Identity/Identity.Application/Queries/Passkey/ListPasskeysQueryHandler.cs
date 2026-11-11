using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Passkey;

/// <summary>
/// Query handler for retrieving all enrolled passkeys for the current authenticated admin.
/// Follows Clean Architecture CQRS rules: returns Result containing the read-only list.
/// </summary>
public sealed class ListPasskeysQueryHandler
    : IRequestHandler<ListPasskeysQuery, Result<IReadOnlyList<PasskeyListResponse>>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdEncryptionService _idEncryptionService;

    public ListPasskeysQueryHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdEncryptionService idEncryptionService
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _idEncryptionService = idEncryptionService;
    }

    public async Task<Result<IReadOnlyList<PasskeyListResponse>>> Handle(
        ListPasskeysQuery request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId.Value, ct);

        IReadOnlyList<PasskeyListResponse> list = passkeys
            .Select(p => new PasskeyListResponse(
                Id: _idEncryptionService.Encrypt(p.Id),
                DeviceName: p.DeviceName,
                CredentialIdMasked: !string.IsNullOrEmpty(p.CredentialId) && p.CredentialId.Length > 8
                    ? p.CredentialId[..8] + "..."
                    : p.CredentialId ?? string.Empty,
                CreatedAt: p.CreatedAt,
                LastUsedAt: p.LastUsedAt,
                Transports: p.Transports,
                IsDiscoverable: p.IsDiscoverable,
                Aaguid: p.Aaguid,
                ModelName: WebAuthnChallengeHelper.DetectModelName(p.Aaguid, p.DeviceName)
            ))
            .ToList();

        return Result<IReadOnlyList<PasskeyListResponse>>.Success(list);
    }
}
