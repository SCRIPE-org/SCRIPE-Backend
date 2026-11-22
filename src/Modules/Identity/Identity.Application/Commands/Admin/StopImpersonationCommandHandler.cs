using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for stopping admin impersonation.
/// Reads ImpersonatorAdminId from the current refresh token to restore the original admin session.
/// </summary>
public sealed class StopImpersonationCommandHandler
    : IRequestHandler<StopImpersonationCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="StopImpersonationCommandHandler"/> class.
    /// </summary>
    public StopImpersonationCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        ICurrentUser currentUser,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _currentUser = currentUser;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the stop impersonation operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        StopImpersonationCommand request,
        CancellationToken ct
    )
    {
        // 1. Find the current refresh token to get ImpersonatorAdminId
        var currentToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (currentToken == null || !currentToken.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        // The route requires an authenticated admin, but the supplied refresh token is a
        // separate bearer credential. Bind it to that admin before using its impersonator
        // reference to mint credentials for a more privileged account.
        if (
            !_currentUser.IsAdmin
            || !currentToken.AdminId.HasValue
            || currentToken.AdminId != _currentUser.Id
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        if (!currentToken.ImpersonatorAdminId.HasValue)
        {
            return Error.Validation(
                "NOT_IMPERSONATING",
                "Current session is not an impersonation session"
            );
        }

        var impersonatorId = currentToken.ImpersonatorAdminId.Value;

        // 2. Load the original admin
        var originalAdmin = await _adminRepository.GetWithRolesAsync(impersonatorId, ct);

        if (originalAdmin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (
            originalAdmin.TenantId.HasValue
            && originalAdmin.Tenant is { } tenant
            && (!tenant.IsActive || tenant.IsDeleted || tenant.IsSuspended)
        )
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!originalAdmin.IsActive || originalAdmin.IsDeleted || !originalAdmin.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (originalAdmin.LockoutEnd.HasValue && originalAdmin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);
        }

        // 3. Extract token data for the original admin
        var tokenData = _adminSecurityService.ExtractTokenData(originalAdmin);

        // 4. Prime the permission cache for the original admin
        _permissionCache.PrimeCache(
            originalAdmin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // 5. Generate new tokens for the original admin
        var accessToken = _jwtService.GenerateAdminToken(
            originalAdmin.Id,
            originalAdmin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
        );

        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = originalAdmin.Id,
            ImpersonatorAdminId = null, // Not an impersonation session
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = _currentUser.UserAgent ?? "Restored from impersonation",
            IpAddress = _currentUser.IpAddress,
        };

        var rotationSucceeded = await _unitOfWork.ExecuteInTransactionAsync(
            async transactionCt =>
            {
                if (
                    !await _refreshTokenRepository.TryRevokeAsync(
                        currentToken.Id,
                        "Impersonation stopped",
                        refreshTokenValue,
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
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

        // 6. Audit
        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "StopImpersonation",
                EntityType = "Admin",
                EntityId = impersonatorId.ToString(),
                Metadata =
                    $"{{ \"details\": \"Admin '{originalAdmin.Username}' restored from impersonation\" }}",
                UserId = impersonatorId,
                Username = originalAdmin.Username,
                IsAdmin = true,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        // 7. Return TokenResponse for CookieAuthMiddleware
        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
