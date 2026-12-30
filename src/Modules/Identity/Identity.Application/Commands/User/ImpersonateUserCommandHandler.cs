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

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for user impersonation.
/// Generates full token pair (access + refresh) so CookieAuthMiddleware
/// can set the refresh token as httpOnly cookie, making impersonation
/// survive page reloads.
/// </summary>
public sealed partial class ImpersonateUserCommandHandler
    : IRequestHandler<ImpersonateUserCommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImpersonateUserCommandHandler"/> class.
    /// </summary>
    public ImpersonateUserCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ICurrentUser currentUser,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _currentUser = currentUser;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
    }

    /// <summary>
    /// Handles the impersonate user operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ImpersonateUserCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsPersonalAccessToken)
        {
            return Identity.Application.Services.AccountScopePolicyHelper.Forbidden(_l);
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Nested impersonation is not permitted while an impersonation session is active."
            );
        }

        // 1. Validate Target User
        var decryptedIdOrNull = _idEncryption.TryDecrypt(request.UserId);
        if (decryptedIdOrNull is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var decryptedId = decryptedIdOrNull.Value;

        if (_currentUser.Id is { } callerId && decryptedId == callerId)
        {
            return Error.Validation(
                ErrorCodes.UserCannotImpersonate,
                "Operators cannot impersonate their own account."
            );
        }

        // Use GetWithRolesAsync to ensure permissions can be generated
        var user = await _userRepository.GetWithRolesAsync(decryptedId, ct);

        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Security: Prevent accessing users from other tenants (IDOR protection)
        if (_currentUser.TenantId.HasValue)
        {
            if (user.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")); // Mask existence
            }
        }
        else if (!_currentUser.IsSystemProtectedUser)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")); // Mask existence
        }

        if (!user.IsActive || !user.IsAccountActivated || user.IsDeleted)
        {
            return Error.Validation(
                ErrorCodes.UserCannotImpersonate,
                _l["user.cannotImpersonateInactive"]
            );
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            var minutes = Math.Max(
                1,
                (int)Math.Ceiling((user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes)
            );
            return Error.Validation(
                ErrorCodes.UserCannotImpersonate,
                _l["auth.accountLocked", new { minutes }]
            );
        }

        if (user.Tenant is { IsActive: false } or { IsDeleted: true } or { IsSuspended: true })
        {
            var locKey =
                user.Tenant.IsSuspended && user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Validation(ErrorCodes.UserCannotImpersonate, _l[locKey]);
        }

        // 2. Extract token data using the shared security service
        var tokenData = _userSecurityService.ExtractTokenData(user);

        // ── TARGET-PRIVILEGE CEILING ─────────────────────────────────────────
        //
        // Enforces target privilege ceiling: impersonation mints a token for the
        // target user, meaning all permissions, scopes, and field-level security
        // resolve to the target's effective identity. A caller cannot choose an
        // identity more privileged than their own.
        //
        // Until this gate, the only checks were "the user exists", "same tenant"
        // and "is active" — so a tenant user restricted from `salary` could
        // impersonate an unrestricted colleague and read it. One API call, no exotic
        // preconditions, and it defeated role-level, group-level and custom-field
        // restriction alike because all three read one property.
        //
        // Deliberately NOT the alternative fix (keeping the impersonator's
        // restrictions active during the session): that would split the identity
        // model in two — restrictions from one user, permissions and scopes from
        // another — and would still leave the real hole open, since a user who can
        // impersonate someone with broader PERMISSIONS is over-privileged whether or
        // not their fields are masked.
        //
        // The system-protected user is exempt, for two reasons. It is the
        // break-glass identity and already holds every permission, so the checks
        // below can only ever pass for it — and if the permission cache were
        // degraded, an unexempted check would fail CLOSED and lock the one account
        // that exists to recover from that. Same exemption the field-projection
        // middleware and CustomFieldRestrictionResolver already make.
        if (!_currentUser.IsSystemProtectedUser)
        {
            var ceilingError = CheckTargetPrivilegeCeiling(user, tokenData);
            if (ceilingError is not null)
            {
                return ceilingError;
            }
        }

        // 3. Prime the permission cache for the impersonated user
        _permissionCache.PrimeCache(
            user.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );
        _permissionCache.PrimeRecordScopesAndGrants(
            user.Id,
            tokenData.PermissionRecordScopes,
            tokenData.BoundGrants,
            user.NearestDelegationBoundaryUtc
        );

        // 4. Issue impersonation session (8h fixed cap, skips concurrent-session pruning & password-expiry override)
        var impersonatorId = _currentUser.Id;
        var effectiveImpersonatorId = impersonatorId != Guid.Empty ? impersonatorId : (Guid?)null;
        TokenResponse response;
        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
                    PreloadedUserWithRoles: user,
                    ImpersonatorUserId: effectiveImpersonatorId,
                    EnforceConcurrentSessionLimit: false,
                    CommitUnitOfWork: false,
                    RecordLoginActivity: false,
                    DeviceInfo: _currentUser.UserAgent ?? "Impersonation",
                    IpAddress: _currentUser.IpAddress
                ),
                ct
            );
            if (issued.IsFailure)
                return Result.Failure<TokenResponse>(issued.Error);
            response = issued.Value.Tokens;
        }
        else
        {
            response = await IssueLegacyImpersonationTokensAsync(
                user,
                tokenData,
                effectiveImpersonatorId,
                ct
            );
        }

        // 5. Log Audit Event and persist atomically
        var impersonatorName = _currentUser.Username;
        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "Impersonate",
                EntityType = "User",
                EntityId = request.UserId,
                Metadata =
                    $"{{ \"details\": \"User '{impersonatorName}' impersonated '{user.Username}'\" }}",
                UserId = impersonatorId,
                Username = impersonatorName,
                IsOperationalUser = _currentUser.IsOperationalUser,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return response;
    }
}
