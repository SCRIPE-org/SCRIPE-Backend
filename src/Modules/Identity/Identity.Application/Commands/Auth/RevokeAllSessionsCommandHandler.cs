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
/// Handler for RevokeAllSessionsCommand
/// </summary>
public sealed class RevokeAllSessionsCommandHandler : IRequestHandler<RevokeAllSessionsCommand, Result<int>>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public RevokeAllSessionsCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService
    )
    {
        _tokenRepository = tokenRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result<int>> Handle(RevokeAllSessionsCommand request, CancellationToken ct)
    {
        // Get count before revoking
        var activeSessions = await _tokenRepository.GetActiveByAdminIdAsync(request.AdminId, ct);

        string? currentTokenHash = null;
        if (!string.IsNullOrEmpty(request.CurrentRefreshToken))
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(request.CurrentRefreshToken));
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
