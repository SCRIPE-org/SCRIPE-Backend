using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for revoking/invalidating a refresh token (logout)
/// </summary>
public sealed class RevokeRefreshTokenCommandHandler
    : IRequestHandler<RevokeRefreshTokenCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAccountRevocationCache _accountRevocationCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeRefreshTokenCommandHandler"/> class.
    /// </summary>
    public RevokeRefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache,
        IAccountRevocationCache accountRevocationCache
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
        _accountRevocationCache = accountRevocationCache;
    }

    /// <summary>
    /// Handles the revoke refresh token operation.
    /// </summary>
    public async Task<Result> Handle(RevokeRefreshTokenCommand request, CancellationToken ct)
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
        {
            return Result.Success(); // Silent success - token already invalid
        }

        var accountId = token.AdminId ?? token.UserId;

        // A duplicate logout is idempotent. Reassert only the timestamp persisted on the token
        // so an old bearer credential cannot advance the account cutoff and invalidate a later
        // login. The initial logout writes its account cutoff before the database transaction
        // commits; a cache failure therefore rolls the token changes back and the caller can retry.
        if (token.RevokedAt.HasValue)
        {
            if (
                accountId.HasValue
                && !await _accountRevocationCache.IsTokenRevokedAsync(
                    accountId.Value,
                    token.RevokedAt.Value,
                    ct
                )
            )
            {
                await _accountRevocationCache.MarkRevokedAtAsync(
                    accountId.Value,
                    token.RevokedAt.Value,
                    ct
                );
            }

            return Result.Success();
        }

        // Only a successful transition of the presented, currently active token authorizes
        // this logout request to revoke the rest of the account's sessions. In particular, an
        // expired retained row or a concurrent loser must not let an old token cancel a fresh login.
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

                await RevokeAccountTokensAsync(token, accountId, transactionCt);

                return true;
            },
            ct
        );

        if (!logoutApplied)
        {
            // A concurrent refresh may win the active-token CAS and create a replacement between
            // the initial read and logout. Re-read the authoritative row and revoke the account
            // only when ReplacedByToken confirms that rotation won; an expired token or a
            // concurrent duplicate logout must not invalidate a later login.
            var latestToken = await _refreshTokenRepository.GetByTokenAsync(
                request.RefreshToken,
                ct
            );
            if (latestToken?.ReplacedByToken is not null)
            {
                await RevokeAccountSessionsAsync(latestToken, ct);
            }

            return Result.Success();
        }

        if (token.AdminId.HasValue)
            _permissionCache.InvalidateAdmin(token.AdminId.Value);

        return Result.Success();
    }

    private async Task RevokeAccountSessionsAsync(RefreshToken token, CancellationToken ct)
    {
        var accountId = token.AdminId ?? token.UserId;
        await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                await RevokeAccountTokensAsync(token, accountId, transactionCt);
                return true;
            },
            ct
        );

        if (token.AdminId.HasValue)
            _permissionCache.InvalidateAdmin(token.AdminId.Value);
    }

    private async Task RevokeAccountTokensAsync(
        RefreshToken token,
        Guid? accountId,
        CancellationToken ct
    )
    {
        if (token.AdminId.HasValue)
        {
            await _refreshTokenRepository.RevokeAllForAdminAsync(
                token.AdminId.Value,
                "User logged out",
                ct
            );
        }
        else if (token.UserId.HasValue)
        {
            await _refreshTokenRepository.RevokeAllForUserAsync(
                token.UserId.Value,
                "User logged out",
                ct
            );
        }

        // Persist the access-token cutoff before UnitOfWork saves and commits the refresh-token
        // revocations. If the cache is unavailable, the database transaction rolls back.
        if (accountId.HasValue)
            await _accountRevocationCache.MarkRevokedAsync(accountId.Value, ct);
    }
}
