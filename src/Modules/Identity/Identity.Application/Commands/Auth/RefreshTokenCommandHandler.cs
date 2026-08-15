using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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
public sealed class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, Result<TokenResponse>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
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



        if (token.RevokedAt.HasValue)
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

        if (token.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedReason = "Replaced by new token";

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
            ExpiresAt = token.StaySignedIn ? DateTime.UtcNow.AddDays(7) : DateTime.UtcNow.AddHours(24),
            StaySignedIn = token.StaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        token.ReplacedByToken = newRefreshTokenValue;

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
                    admin.TenantId.Value, ct);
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

        await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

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
}

