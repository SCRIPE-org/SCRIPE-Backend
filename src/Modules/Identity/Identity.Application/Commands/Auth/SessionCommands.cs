using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public RevokeSessionCommandHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result> Handle(RevokeSessionCommand request, CancellationToken ct)
    {
        var tokenId = _idEncryption.Decrypt(request.TokenId);
        if (tokenId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("session") }]
            );
        }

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
