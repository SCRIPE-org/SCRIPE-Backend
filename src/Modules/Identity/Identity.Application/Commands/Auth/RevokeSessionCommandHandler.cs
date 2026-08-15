using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;


/// <summary>
/// Handler for RevokeSessionCommand
/// </summary>
public sealed class RevokeSessionCommandHandler : IRequestHandler<RevokeSessionCommand, Result>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly ILocalizer _l;

    public RevokeSessionCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountRevocationCache revocationCache,
        ILocalizer localizer
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _revocationCache = revocationCache;
        _l = localizer;
    }

    public async Task<Result> Handle(RevokeSessionCommand request, CancellationToken ct)
    {
        var tokenIdDecrypted = _idEncryption.TryDecrypt(request.TokenId);
        if (tokenIdDecrypted is null || tokenIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("session") }]
            );
        }
        var tokenId = tokenIdDecrypted.Value;

        var token = await _tokenRepository.GetByIdAsync(tokenId, ct);
        if (token == null || token.AdminId != request.AdminId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("session"));
        }

        if (token.RevokedAt != null)
        {
            return Error.Validation(ErrorCodes.SessionAlreadyRevoked, _l["session.alreadyRevoked"]);
        }

        token.Revoke("manual_revocation");
        await _unitOfWork.SaveChangesAsync(ct);

        // Revoking the refresh token alone doesn't touch the access token this session's device
        // may already be holding — it would otherwise stay valid for its full remaining
        // lifetime. Mark the account so the next request with that token is rejected outright.
        _revocationCache.MarkRevoked(request.AdminId);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.SessionRevoked,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    AdminId = request.AdminId,
                    TokenId = tokenId,
                    DeviceInfo = token.DeviceInfo,
                }
            ),
            ct
        );

        return Result.Success();
    }
}
