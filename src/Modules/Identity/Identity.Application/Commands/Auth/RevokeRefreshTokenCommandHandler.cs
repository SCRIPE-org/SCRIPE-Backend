using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for revoking/invalidating a refresh token (logout)
/// </summary>
public sealed class RevokeRefreshTokenCommandHandler : ICommandHandler<RevokeRefreshTokenCommand>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminPermissionCache _permissionCache;

    public RevokeRefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
    }

    public async Task<Result> Handle(RevokeRefreshTokenCommand request, CancellationToken ct)
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
        {
            return Result.Success(); // Silent success - token already invalid
        }

        if (!token.RevokedAt.HasValue)
        {
            token.RevokedAt = DateTime.UtcNow;
            token.RevokedReason = "User logged out";
            await _unitOfWork.SaveChangesAsync(ct);

            // Defense-in-depth: clear cached permissions on logout
            // If access token is stolen, attacker gets empty permissions
            if (token.AdminId.HasValue)
            {
                _permissionCache.InvalidateAdmin(token.AdminId.Value);
            }
        }

        return Result.Success();
    }
}
