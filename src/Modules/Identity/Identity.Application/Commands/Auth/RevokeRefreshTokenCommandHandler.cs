using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for revoking/invalidating a refresh token (single-device logout).
/// Revokes only the presented refresh token (or its forward rotation replacement chain if a
/// concurrent refresh raced logout) while leaving sibling devices/sessions unaffected.
/// </summary>
public sealed class RevokeRefreshTokenCommandHandler
    : IRequestHandler<RevokeRefreshTokenCommand, Result>
{
    private const int MaxReplacementChainDepth = 32;

    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAccountRevocationCache _accountRevocationCache;
    private readonly ICurrentUser? _currentUser;
    private readonly IJwtService? _jwtService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeRefreshTokenCommandHandler"/> class.
    /// </summary>
    public RevokeRefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache,
        IAccountRevocationCache accountRevocationCache,
        ICurrentUser? currentUser = null,
        IJwtService? jwtService = null
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
        _accountRevocationCache = accountRevocationCache;
        _currentUser = currentUser;
        _jwtService = jwtService;
    }

    /// <summary>
    /// Handles the single-device revoke refresh token operation.
    /// </summary>
    public async Task<Result> Handle(RevokeRefreshTokenCommand request, CancellationToken ct)
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
        {
            return Result.Success(); // Silent success - token already invalid
        }

        var accountId = token.AdminId ?? token.UserId;

        if (token.RevokedAt.HasValue)
        {
            await RevokeCurrentDeviceJtiAsync(accountId, ct);
            return Result.Success();
        }

        var logoutApplied = await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                if (
                    !await _refreshTokenRepository.TryRevokeAsync(
                        token.Id,
                        "User logged out",
                        ct: transactionCt
                    )
                )
                {
                    return false;
                }

                await RevokeCurrentDeviceJtiAsync(accountId, transactionCt);
                return true;
            },
            ct
        );

        if (!logoutApplied)
        {
            // A concurrent refresh may win the active-token CAS and create a replacement between
            // the initial read and logout. Walk ONLY this token's forward ReplacedByToken chain so
            // sibling devices/sessions remain signed in.
            var latestToken = await _refreshTokenRepository.GetByTokenAsync(
                request.RefreshToken,
                ct
            );
            if (!string.IsNullOrWhiteSpace(latestToken?.ReplacedByToken))
            {
                await RevokeReplacementChainAsync(latestToken, accountId, ct);
            }
            else
            {
                await RevokeCurrentDeviceJtiAsync(accountId, ct);
                return Result.Success();
            }
        }

        if (token.AdminId.HasValue)
            _permissionCache.InvalidateAdmin(token.AdminId.Value);

        return Result.Success();
    }

    private async Task RevokeReplacementChainAsync(
        RefreshToken headToken,
        Guid? accountId,
        CancellationToken ct
    )
    {
        await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                var visitedIds = new HashSet<Guid> { headToken.Id };
                var nextTokenLookup = headToken.ReplacedByToken;

                for (
                    var depth = 0;
                    depth < MaxReplacementChainDepth
                        && !string.IsNullOrWhiteSpace(nextTokenLookup);
                    depth++
                )
                {
                    var child = await _refreshTokenRepository.GetByTokenAsync(
                        nextTokenLookup,
                        transactionCt
                    );
                    if (child is null || !visitedIds.Add(child.Id))
                    {
                        break;
                    }

                    if (!child.RevokedAt.HasValue)
                    {
                        await _refreshTokenRepository.TryRevokeAsync(
                            child.Id,
                            "User logged out",
                            ct: transactionCt
                        );
                    }

                    nextTokenLookup = child.ReplacedByToken;
                }

                await RevokeCurrentDeviceJtiAsync(accountId, transactionCt);
                return true;
            },
            ct
        );
    }

    private async Task RevokeCurrentDeviceJtiAsync(Guid? accountId, CancellationToken ct)
    {
        if (
            _currentUser is null
            || !accountId.HasValue
            || _currentUser.Id != accountId.Value
        )
        {
            return;
        }

        var jti = _currentUser.GetClaim("jti");
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        var expiryMinutes = _jwtService?.ExpiryMinutes is > 0 ? _jwtService.ExpiryMinutes : 30;
        await _accountRevocationCache.MarkJtiRevokedAsync(
            jti,
            TimeSpan.FromMinutes(expiryMinutes),
            ct
        );
    }
}
