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
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeSessionCommandHandler"/> class.
    /// </summary>
    public RevokeSessionCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        ILocalizer localizer
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _l = localizer;
    }

    /// <summary>
    /// Handles the revoke session operation.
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

        if (token.RevokedAt != null)
        {
            // The database transition may have succeeded before the account cutoff cache write
            // failed. Reassert the cutoff on retry so an already-issued access token is not left
            // valid until its natural expiry after the cache recovers.
            if (
                !await _revocationCache.IsTokenRevokedAsync(
                    request.AdminId,
                    token.RevokedAt.Value,
                    ct
                )
            )
            {
                await _revocationCache.MarkRevokedAtAsync(
                    request.AdminId,
                    token.RevokedAt.Value,
                    ct
                );
            }
            _auditHubSubscriptions.RequestAdminRevocation(request.AdminId);
            return Error.Validation(ErrorCodes.SessionAlreadyRevoked, _l["session.alreadyRevoked"]);
        }

        token.Revoke("manual_revocation");
        // Write the fail-closed access-token cutoff before committing the refresh-token revoke.
        // If the cache is unavailable, the database mutation does not commit; if the database
        // save fails afterward, existing tokens may be logged out unnecessarily, but a revoked
        // session cannot be left without its access-token cutoff.
        await _revocationCache.MarkRevokedAtAsync(
            request.AdminId,
            token.RevokedAt ?? DateTime.UtcNow,
            ct
        );
        _auditHubSubscriptions.RequestAdminRevocation(request.AdminId);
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
