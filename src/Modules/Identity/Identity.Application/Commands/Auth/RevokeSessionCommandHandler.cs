using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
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
    private readonly IJwtService? _jwtService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeSessionCommandHandler"/> class.
    /// </summary>
    public RevokeSessionCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions,
        ILocalizer localizer,
        IJwtService? jwtService = null
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _revocationCache = revocationCache;
        _ = auditHubSubscriptions;
        _l = localizer;
        _jwtService = jwtService;
    }

    /// <summary>
    /// Handles the revoke session operation by revoking only the target refresh token and
    /// blacklisting its tracked <c>jti</c> without globally terminating sibling devices or SignalR streams.
    /// </summary>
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

        var expiryMinutes = _jwtService?.ExpiryMinutes is > 0 ? _jwtService.ExpiryMinutes : 30;
        var jtiLifetime = TimeSpan.FromMinutes(expiryMinutes);

        if (token.RevokedAt != null)
        {
            var boundJti = await _revocationCache.GetSessionJtiAsync(token.Id, ct);
            if (
                !string.IsNullOrWhiteSpace(boundJti)
                && !await _revocationCache.IsJtiRevokedAsync(boundJti, ct)
            )
            {
                await _revocationCache.MarkJtiRevokedAsync(boundJti, jtiLifetime, ct);
            }
            return Error.Validation(ErrorCodes.SessionAlreadyRevoked, _l["session.alreadyRevoked"]);
        }

        token.Revoke("manual_revocation");
        // Write per-session JTI blacklist entry before committing the refresh-token revoke so
        // cache failures prevent partial commits while leaving healthy sibling devices intact.
        var sessionJti = await _revocationCache.GetSessionJtiAsync(token.Id, ct);
        if (!string.IsNullOrWhiteSpace(sessionJti))
        {
            await _revocationCache.MarkJtiRevokedAsync(sessionJti, jtiLifetime, ct);
        }
        await _unitOfWork.SaveChangesAsync(ct);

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
