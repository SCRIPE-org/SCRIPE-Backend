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
/// Handler for RevokeAllSessionsCommand
/// </summary>
public sealed class RevokeAllSessionsCommandHandler
    : IRequestHandler<RevokeAllSessionsCommand, Result<int>>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeAllSessionsCommandHandler"/> class.
    /// </summary>
    public RevokeAllSessionsCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions
    )
    {
        _tokenRepository = tokenRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
    }

    /// <summary>
    /// Handles the revoke all sessions operation.
    /// </summary>
    public async Task<Result<int>> Handle(RevokeAllSessionsCommand request, CancellationToken ct)
    {
        // Get count before revoking
        var activeSessions = await _tokenRepository.GetActiveByAdminIdAsync(request.AdminId, ct);

        string? currentTokenHash = null;
        if (!string.IsNullOrEmpty(request.CurrentRefreshToken))
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(request.CurrentRefreshToken)
            );
            currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();
        }

        var revokeCount = activeSessions.Count(t => t.Token != currentTokenHash);

        if (revokeCount == 0)
        {
            return 0;
        }

        await _tokenRepository.RevokeAllExceptAsync(
            request.AdminId,
            request.CurrentRefreshToken ?? "",
            "revoke_all_sessions"
        );

        await _unitOfWork.SaveChangesAsync(ct);
        // Clear audit streams after the durable session revocation, even if the independent
        // account-cutoff cache write below fails.
        _auditHubSubscriptions.RequestAdminRevocation(request.AdminId);

        // Revoking the other refresh tokens alone doesn't touch any access token those other
        // devices may already be holding — it would otherwise stay valid for its full remaining
        // lifetime (SF-6, same gap RevokeSessionCommandHandler closes for a single session). Mark
        // the whole account so the next request with any pre-existing token is rejected outright.
        // This also affects the caller's own current access token (the cache can't distinguish
        // "this device" from "the others" since access tokens carry no per-device identifier) —
        // that device's refresh token is deliberately excluded from revocation, so it silently
        // mints a fresh, post-mark access token on its next refresh instead of being logged out.
        await _revocationCache.MarkRevokedAsync(request.AdminId, ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.AllSessionsRevoked,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, RevokedCount = revokeCount }
            ),
            ct
        );

        return revokeCount;
    }
}
