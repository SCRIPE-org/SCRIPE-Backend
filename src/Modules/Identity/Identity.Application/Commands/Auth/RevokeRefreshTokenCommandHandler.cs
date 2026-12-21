using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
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
    private readonly ISudoService? _sudoService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeRefreshTokenCommandHandler"/> class.
    /// </summary>
    public RevokeRefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IIdentityUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache,
        IAccountRevocationCache accountRevocationCache,
        ICurrentUser? currentUser = null,
        IJwtService? jwtService = null,
        ISudoService? sudoService = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
        _accountRevocationCache = accountRevocationCache;
        _currentUser = currentUser;
        _jwtService = jwtService;
        _sudoService = sudoService;
        _rlsElevation = rlsElevation;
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

        var accountId = token.AdminId ?? token.CustomerAccountId;
        var revokedJtis = new HashSet<string>(StringComparer.Ordinal);

        if (token.RevokedAt.HasValue)
        {
            await RevokeBoundSessionJtiAsync(token.Id, token.AdminId, revokedJtis, ct);
            await RevokeCurrentDeviceJtiAsync(accountId, revokedJtis, ct);
            if (token.AdminId.HasValue && _sudoService is not null && revokedJtis.Count == 0)
                await _sudoService.LockAsync(token.AdminId.Value, ct);
            return Result.Success();
        }

        // Caller proved possession of the opaque refresh token secret above; elevate strictly
        // to revoke that token (or its forward replacement chain) even when an authenticated
        // caller logs out under a switched X-Tenant-Context.
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            "RevokeRefreshTokenCommandHandler.RevokePresentedToken"
        );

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

                await RevokeBoundSessionJtiAsync(
                    token.Id,
                    token.AdminId,
                    revokedJtis,
                    transactionCt
                );
                await RevokeCurrentDeviceJtiAsync(accountId, revokedJtis, transactionCt);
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
                await RevokeReplacementChainAsync(latestToken, accountId, revokedJtis, ct);
            }
            else
            {
                await RevokeBoundSessionJtiAsync(token.Id, token.AdminId, revokedJtis, ct);
                await RevokeCurrentDeviceJtiAsync(accountId, revokedJtis, ct);
                if (token.AdminId.HasValue && _sudoService is not null && revokedJtis.Count == 0)
                    await _sudoService.LockAsync(token.AdminId.Value, ct);
                return Result.Success();
            }
        }

        if (token.AdminId.HasValue)
        {
            _permissionCache.InvalidateAdmin(token.AdminId.Value);
            if (
                _sudoService is not null
                && (_currentUser?.Id == token.AdminId.Value || revokedJtis.Count == 0)
            )
                await _sudoService.LockAsync(token.AdminId.Value, ct);
        }

        return Result.Success();
    }

    private async Task RevokeReplacementChainAsync(
        RefreshToken headToken,
        Guid? accountId,
        HashSet<string> revokedJtis,
        CancellationToken ct
    )
    {
        await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                var visitedIds = new HashSet<Guid> { headToken.Id };
                await RevokeBoundSessionJtiAsync(
                    headToken.Id,
                    headToken.AdminId,
                    revokedJtis,
                    transactionCt
                );
                var nextTokenLookup = headToken.ReplacedByToken;

                for (
                    var depth = 0;
                    depth < MaxReplacementChainDepth && !string.IsNullOrWhiteSpace(nextTokenLookup);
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

                    await RevokeBoundSessionJtiAsync(
                        child.Id,
                        child.AdminId,
                        revokedJtis,
                        transactionCt
                    );
                    nextTokenLookup = child.ReplacedByToken;
                }

                await RevokeCurrentDeviceJtiAsync(accountId, revokedJtis, transactionCt);
                return true;
            },
            ct
        );
    }

    private async Task RevokeBoundSessionJtiAsync(
        Guid refreshTokenId,
        Guid? adminId,
        HashSet<string> revokedJtis,
        CancellationToken ct
    )
    {
        var boundJti = await _accountRevocationCache.GetSessionJtiAsync(refreshTokenId, ct);
        if (string.IsNullOrWhiteSpace(boundJti) || !revokedJtis.Add(boundJti))
            return;

        var expiryMinutes = _jwtService?.ExpiryMinutes is > 0 ? _jwtService.ExpiryMinutes : 30;
        await _accountRevocationCache.MarkJtiRevokedAsync(
            boundJti,
            TimeSpan.FromMinutes(expiryMinutes),
            ct
        );
        if (adminId.HasValue && _sudoService is not null)
            await _sudoService.LockSessionAsync(adminId.Value, boundJti, ct);
    }

    private async Task RevokeCurrentDeviceJtiAsync(
        Guid? accountId,
        HashSet<string> revokedJtis,
        CancellationToken ct
    )
    {
        if (_currentUser is null || !accountId.HasValue || _currentUser.Id != accountId.Value)
        {
            return;
        }

        var jti = _currentUser.GetClaim("jti");
        if (string.IsNullOrWhiteSpace(jti) || !revokedJtis.Add(jti))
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
