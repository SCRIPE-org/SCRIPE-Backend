using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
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
    private readonly IJwtService? _jwtService;
    private readonly ISudoService? _sudoService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeAllSessionsCommandHandler"/> class.
    /// </summary>
    public RevokeAllSessionsCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions,
        IJwtService? jwtService = null,
        ISudoService? sudoService = null
    )
    {
        _tokenRepository = tokenRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
        _jwtService = jwtService;
        _sudoService = sudoService;
    }

    /// <summary>
    /// Handles the revoke all sessions operation. When an active caller session is preserved,
    /// blacklists each revoked sibling session's bound <c>jti</c> so the caller's refresh token is
    /// not rejected by an account-wide cutoff timestamp.
    /// </summary>
    public async Task<Result<int>> Handle(RevokeAllSessionsCommand request, CancellationToken ct)
    {
        var activeSessions = await _tokenRepository.GetActiveByAdminIdAsync(request.AdminId, ct);

        string? currentTokenHash = null;
        if (!string.IsNullOrEmpty(request.CurrentRefreshToken))
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(request.CurrentRefreshToken)
            );
            currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();
        }

        var preservedCurrentSession =
            currentTokenHash is not null
            && activeSessions.Any(t =>
                string.Equals(t.Token, currentTokenHash, StringComparison.OrdinalIgnoreCase)
            );
        var sessionsToRevoke = activeSessions
            .Where(t =>
                !string.Equals(t.Token, currentTokenHash, StringComparison.OrdinalIgnoreCase)
            )
            .ToList();

        if (sessionsToRevoke.Count == 0)
        {
            return 0;
        }

        await _tokenRepository.RevokeAllExceptAsync(
            request.AdminId,
            request.CurrentRefreshToken ?? "",
            "revoke_all_sessions",
            ct
        );

        var expiryMinutes = _jwtService?.ExpiryMinutes is > 0 ? _jwtService.ExpiryMinutes : 30;
        var jtiLifetime = TimeSpan.FromMinutes(expiryMinutes);

        if (preservedCurrentSession)
        {
            await BlacklistSessionJtisAsync(sessionsToRevoke, jtiLifetime, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            _auditHubSubscriptions.RequestAdminRevocation(request.AdminId);
        }
        else
        {
            await _unitOfWork.SaveChangesAsync(ct);
            // Clear audit streams after durable revocation, even if cutoff cache write fails.
            _auditHubSubscriptions.RequestAdminRevocation(request.AdminId);
            await _revocationCache.MarkRevokedAsync(request.AdminId, ct);
            await BlacklistSessionJtisAsync(sessionsToRevoke, jtiLifetime, ct);
            if (_sudoService is not null)
                await _sudoService.LockAsync(request.AdminId, ct);
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.AllSessionsRevoked,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    AdminId = request.AdminId,
                    RevokedCount = sessionsToRevoke.Count,
                    PreservedCurrentSession = preservedCurrentSession,
                }
            ),
            ct
        );

        return sessionsToRevoke.Count;
    }

    private async Task BlacklistSessionJtisAsync(
        IReadOnlyList<RefreshToken> sessions,
        TimeSpan jtiLifetime,
        CancellationToken ct
    )
    {
        foreach (var session in sessions)
        {
            var sessionJti = await _revocationCache.GetSessionJtiAsync(session.Id, ct);
            if (!string.IsNullOrWhiteSpace(sessionJti))
            {
                await _revocationCache.MarkJtiRevokedAsync(sessionJti, jtiLifetime, ct);
            }
        }
    }
}
