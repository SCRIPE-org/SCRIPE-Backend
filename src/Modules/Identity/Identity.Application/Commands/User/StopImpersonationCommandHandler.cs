using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for stopping user impersonation.
/// Reads ImpersonatorUserId from the current refresh token to restore the original user session.
/// </summary>
public sealed class StopImpersonationCommandHandler
    : IRequestHandler<StopImpersonationCommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly ICurrentUser _currentUser;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAccountRevocationCache? _accountRevocationCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="StopImpersonationCommandHandler"/> class.
    /// </summary>
    public StopImpersonationCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        ICurrentUser currentUser,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        IAccountRevocationCache? accountRevocationCache = null
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _currentUser = currentUser;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _accountRevocationCache = accountRevocationCache;
    }

    /// <summary>
    /// Handles the stop impersonation operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        StopImpersonationCommand request,
        CancellationToken ct
    )
    {
        // 1. Find the current refresh token to get ImpersonatorUserId
        var currentToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (currentToken == null || !currentToken.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        // The route requires an authenticated user, but the supplied refresh token is a
        // separate bearer credential. Bind it to that user before using its impersonator
        // reference to mint credentials for a more privileged account.
        if (
            !_currentUser.IsOperationalUser
            || !currentToken.UserId.HasValue
            || currentToken.UserId != _currentUser.Id
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionInvalidToken, _l["session.invalidToken"]);
        }

        if (!currentToken.ImpersonatorUserId.HasValue)
        {
            return Error.Validation(
                "NOT_IMPERSONATING",
                "Current session is not an impersonation session"
            );
        }

        var impersonatorId = currentToken.ImpersonatorUserId.Value;

        if (_accountRevocationCache is not null)
        {
            var targetRevoked = await _accountRevocationCache.IsTokenRevokedAsync(
                currentToken.UserId.Value,
                currentToken.CreatedAt,
                ct
            );
            var impersonatorRevoked = await _accountRevocationCache.IsTokenRevokedAsync(
                impersonatorId,
                currentToken.CreatedAt,
                ct
            );
            if (targetRevoked || impersonatorRevoked)
            {
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
            }
        }

        // 2. Load the original user
        var originalUser = await _userRepository.GetWithRolesAsync(impersonatorId, ct);

        if (originalUser == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (
            originalUser.TenantId.HasValue
            && originalUser.Tenant is { } tenant
            && (!tenant.IsActive || tenant.IsDeleted || tenant.IsSuspended)
        )
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!originalUser.IsActive || originalUser.IsDeleted || !originalUser.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (originalUser.LockoutEnd.HasValue && originalUser.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                    _l,
                    originalUser.LockoutEnd
                )
            );
        }

        // 3. Extract token data for the original user
        var tokenData = _userSecurityService.ExtractTokenData(originalUser);

        // 4. Prime the permission cache for the original user
        _permissionCache.PrimeCache(
            originalUser.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        // 5. Atomically revoke impersonation token, restore original user session, and audit
        if (_sessionIssuerService is not null)
        {
            var sessionOutcome = await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCt =>
                {
                    var issued = await _sessionIssuerService.IssueUserSessionAsync(
                        new UserSessionIssueRequest(
                            User: originalUser,
                            PreloadedUserWithRoles: originalUser,
                            StaySignedIn: currentToken.StaySignedIn,
                            DeviceInfo: _currentUser.UserAgent ?? "Restored from impersonation",
                            IpAddress: _currentUser.IpAddress,
                            ReplaceRefreshToken: currentToken,
                            ReplaceReason: "Impersonation stopped",
                            CommitUnitOfWork: false,
                            RecordLoginActivity: false
                        ),
                        transactionCt
                    );
                    if (issued.IsFailure)
                    {
                        return Result.Failure<TokenResponse>(issued.Error);
                    }

                    await WriteStopAuditLogAsync(
                        impersonatorId,
                        originalUser.Username,
                        transactionCt
                    );
                    await _unitOfWork.SaveChangesAsync(transactionCt);
                    return Result.Success(issued.Value.Tokens);
                },
                ct
            );
            return sessionOutcome;
        }

        var now = DateTime.UtcNow;
        var accessToken = _jwtService.GenerateUserToken(
            originalUser.Id,
            originalUser.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = originalUser.Id,
            TenantId = originalUser.TenantId,
            ImpersonatorUserId = null,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
            AbsoluteExpiresAt = now.AddDays(7),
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

        await WriteStopAuditLogAsync(impersonatorId, originalUser.Username, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now)
        );
    }

    private Task WriteStopAuditLogAsync(
        Guid impersonatorId,
        string username,
        CancellationToken ct
    ) =>
        _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "StopImpersonation",
                EntityType = "User",
                EntityId = impersonatorId.ToString(),
                Metadata = $"{{ \"details\": \"User '{username}' restored from impersonation\" }}",
                UserId = impersonatorId,
                Username = username,
                IsOperationalUser = true,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );
}
