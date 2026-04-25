using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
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
public sealed class RefreshTokenCommandHandler : ICommandHandler<RefreshTokenCommand, TokenResponse>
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
        Console.WriteLine(
            $"[DEBUG-HANDLER] Received RefreshTokenCommand. Token length: {request.RefreshToken?.Length}, Value: {request.RefreshToken}"
        );

        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
        {
            Console.WriteLine(
                "[DEBUG-HANDLER] GetByTokenAsync returned NULL. Token not found in DB."
            );
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        Console.WriteLine(
            $"[DEBUG-HANDLER] DB Token found! RevokedAt: {token.RevokedAt}, ExpiresAt: {token.ExpiresAt}"
        );

        if (token.RevokedAt.HasValue)
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

        if (token.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized(ErrorCodes.SessionExpired, _l["session.expired"]);

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedReason = "Replaced by new token";

        string accessToken;
        string newRefreshTokenValue = _jwtService.GenerateRefreshToken();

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
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        token.ReplacedByToken = newRefreshTokenValue;

        if (token.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(token.AdminId.Value, ct);
            if (admin == null)
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

            // Block deactivated or soft-deleted admins from refreshing tokens
            if (!admin.IsActive || admin.IsDeleted)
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
        }
        else if (token.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(token.UserId.Value, ct);
            if (user == null)
                return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

            accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);
        }
        else
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Query subscription status for tenant-scoped admins
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
        if (token.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetByIdAsync(token.AdminId.Value, ct);
            if (admin?.TenantId != null)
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

        // Check MustChangePassword for the admin (if applicable)
        var mustChangePassword = false;
        if (token.AdminId.HasValue)
        {
            var adminForFlag = await _adminRepository.GetByIdAsync(token.AdminId.Value, ct);
            mustChangePassword = adminForFlag?.MustChangePassword ?? false;
        }

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: mustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }
}
