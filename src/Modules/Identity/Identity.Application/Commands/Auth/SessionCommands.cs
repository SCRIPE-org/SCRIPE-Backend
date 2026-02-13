using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Revoke a specific session by encrypted token ID
/// </summary>
public sealed record RevokeSessionCommand(Guid AdminId, string TokenId) : ICommand;

/// <summary>
/// Revoke all sessions except the current one
/// </summary>
public sealed record RevokeAllSessionsCommand(Guid AdminId, string? CurrentRefreshToken)
    : ICommand<int>; // Returns count of revoked sessions

/// <summary>
/// Handler for RevokeSessionCommand
/// </summary>
public sealed class RevokeSessionCommandHandler : ICommandHandler<RevokeSessionCommand>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public RevokeSessionCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IAuditService auditService
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    public async Task<Result> Handle(RevokeSessionCommand request, CancellationToken ct)
    {
        var tokenId = _idEncryption.Decrypt(request.TokenId);
        if (tokenId == Guid.Empty)
        {
            return Error.NotFound("Invalid session ID");
        }

        var token = await _tokenRepository.GetByIdAsync(tokenId, ct);
        if (token == null || token.AdminId != request.AdminId)
        {
            return Error.NotFound("Session not found");
        }

        if (token.RevokedAt != null)
        {
            return Error.Validation("Session already revoked");
        }

        token.Revoke("manual_revocation");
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

/// <summary>
/// Handler for RevokeAllSessionsCommand
/// </summary>
public sealed class RevokeAllSessionsCommandHandler : ICommandHandler<RevokeAllSessionsCommand, int>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public RevokeAllSessionsCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IUnitOfWork unitOfWork,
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
        var revokeCount = activeSessions.Count(t => t.Token != request.CurrentRefreshToken);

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
