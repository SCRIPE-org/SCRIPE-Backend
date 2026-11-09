using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for refresh token command.
/// Generates a lean JWT and primes the server-side permission cache.
/// </summary>
public sealed class RefreshTokenCommandHandler
    : IRequestHandler<RefreshTokenCommand, Result<TokenResponse>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IAccountRevocationCache _accountRevocationCache;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;

    public RefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IJwtService jwtService,
        IIdentityUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IAccountRevocationCache accountRevocationCache,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _accountRevocationCache = accountRevocationCache;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
    }

    public async Task<Result<TokenResponse>> Handle(
        RefreshTokenCommand request,
        CancellationToken ct
    )
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);

        var accountId = token.AdminId ?? token.UserId;
        if (
            accountId.HasValue
            && await _accountRevocationCache.IsTokenRevokedAsync(
                accountId.Value,
                token.CreatedAt,
                ct
            )
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (token.RevokedAt.HasValue)
        {
            // A replaced token presented again is refresh-token reuse. Revoke all account
            // sessions so the replacement chain cannot be used to establish a fresh JWT.
            if (token.ReplacedByToken != null)
                await RevokeAccountSessionsAsync(token, ct);

            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        if (token.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);

        string accessToken;
        string newRefreshTokenValue = _jwtService.GenerateRefreshToken();
        var mustChangePassword = false;
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = token.AdminId,
            UserId = token.UserId,
            // Carry impersonation flag across token rotation.
            // Without this, stop-impersonation would fail after the first refresh.
            ImpersonatorAdminId = token.ImpersonatorAdminId,
            Token = newRefreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = token.StaySignedIn
                ? DateTime.UtcNow.AddDays(7)
                : DateTime.UtcNow.AddHours(24),
            StaySignedIn = token.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        if (token.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(token.AdminId.Value, ct);
            if (admin == null)
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

            // Block admins whose tenant has been suspended/canceled/deactivated
            if (admin.TenantId.HasValue)
            {
                var tenant = admin.Tenant;
                if (tenant != null)
                {
                    // Check tenant manual deactivation (IsActive = false, set by platform admin)
                    if (!tenant.IsActive)
                        return Error.Unauthorized(
                            ErrorCodes.AccountDeactivated,
                            _l["auth.tenantDeactivated"]
                        );

                    // Check subscription-driven suspension
                    if (tenant.IsSuspended)
                    {
                        var isCanceled = tenant.SuspensionType == "Canceled";
                        var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                        return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
                    }
                }
            }

            // Block deactivated, soft-deleted, or non-activated admins from refreshing tokens
            if (!admin.IsActive || admin.IsDeleted || !admin.IsAccountActivated)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            // Extract security data and refresh the cache
            var tokenData = _adminSecurityService.ExtractTokenData(admin);

            // Re-prime the cache with fresh data from DB
            _permissionCache.PrimeCache(
                admin.Id,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedAdmin
            );

            // Generate lean JWT (identity claims only)
            accessToken = _jwtService.GenerateAdminToken(
                admin.Id,
                admin.Username,
                tokenData.TenantId,
                tokenData.HierarchyPath,
                admin.MustChangePassword
            );

            // Capture mustChangePassword from the already-loaded admin
            mustChangePassword = admin.MustChangePassword;

            // Query subscription status — reuse the admin already loaded above, no second DB call
            if (admin.TenantId.HasValue)
            {
                var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                    admin.TenantId.Value,
                    ct
                );
                if (subInfo != null)
                {
                    subscriptionStatus = subInfo.Status;
                    gracePhase = subInfo.GracePhase;
                    editionName = subInfo.EditionName;
                }
            }
        }
        else if (token.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(token.UserId.Value, ct);
            if (user == null)
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

            // SF-5: block deactivated or soft-deleted users from refreshing tokens — mirrors
            // the Admin branch above. Without this, a deactivated/deleted user could keep
            // refreshing their session indefinitely.
            if (!user.IsActive || user.IsDeleted)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        }
        else
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        var rotationSucceeded = await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                if (
                    !await _refreshTokenRepository.TryRevokeAsync(
                        token.Id,
                        "Replaced by new token",
                        newRefreshTokenValue,
                        transactionCt
                    )
                )
                {
                    return false;
                }

                await _refreshTokenRepository.AddAsync(newRefreshToken, transactionCt);
                return true;
            },
            ct
        );

        if (!rotationSucceeded)
        {
            // Re-read the authoritative row: a failed CAS also means the token may simply have
            // expired between the initial check and the conditional update. Only a token already
            // replaced by a successful rotation is treated as reuse.
            var latestToken = await _refreshTokenRepository.GetByTokenAsync(
                request.RefreshToken,
                ct
            );
            if (latestToken?.ReplacedByToken != null)
                await RevokeAccountSessionsAsync(latestToken, ct);

            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            StaySignedIn: token.StaySignedIn,
            MustChangePassword: mustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }

    private async Task RevokeAccountSessionsAsync(RefreshToken token, CancellationToken ct)
    {
        await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                if (token.AdminId.HasValue)
                {
                    await _refreshTokenRepository.RevokeAllForAdminAsync(
                        token.AdminId.Value,
                        "Refresh token reuse detected",
                        transactionCt
                    );
                }
                else if (token.UserId.HasValue)
                {
                    await _refreshTokenRepository.RevokeAllForUserAsync(
                        token.UserId.Value,
                        "Refresh token reuse detected",
                        transactionCt
                    );
                }

                var accountId = token.AdminId ?? token.UserId;
                if (accountId.HasValue)
                {
                    // Persist the access-token cutoff before UnitOfWork saves and commits the
                    // refresh-token revocations. Cache failure therefore rolls back the transaction.
                    await _accountRevocationCache.MarkRevokedAsync(accountId.Value, transactionCt);
                }
            },
            ct
        );

        if (token.AdminId.HasValue)
            _permissionCache.InvalidateAdmin(token.AdminId.Value);
    }
}
