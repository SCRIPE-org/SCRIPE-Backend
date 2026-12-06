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
/// Handler for admin impersonation.
/// Generates full token pair (access + refresh) so CookieAuthMiddleware
/// can set the refresh token as httpOnly cookie, making impersonation
/// survive page reloads.
/// </summary>
public sealed partial class ImpersonateAdminCommandHandler
    : IRequestHandler<ImpersonateAdminCommand, Result<TokenResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImpersonateAdminCommandHandler"/> class.
    /// </summary>
    public ImpersonateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ICurrentUser currentUser,
        IAdminSecurityService adminSecurityService,
        IAdminPermissionCache permissionCache,
        IIdentityUnitOfWork unitOfWork,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _adminRepository = adminRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _currentUser = currentUser;
        _adminSecurityService = adminSecurityService;
        _permissionCache = permissionCache;
        _unitOfWork = unitOfWork;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
    }

    /// <summary>
    /// Handles the impersonate admin operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ImpersonateAdminCommand request,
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

        // 1. Validate Target Admin
        var decryptedIdOrNull = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedIdOrNull is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var decryptedId = decryptedIdOrNull.Value;

        if (_currentUser.Id is { } callerId && decryptedId == callerId)
        {
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                "Administrators cannot impersonate their own account."
            );
        }

        // Use GetWithRolesAsync to ensure permissions can be generated
        var admin = await _adminRepository.GetWithRolesAsync(decryptedId, ct);

        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Security: Prevent accessing admins from other tenants (IDOR protection)
        if (_currentUser.TenantId.HasValue)
        {
            if (admin.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")); // Mask existence
            }
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin")); // Mask existence
        }

        if (!admin.IsActive || !admin.IsAccountActivated || admin.IsDeleted)
        {
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                _l["admin.cannotImpersonateInactive"]
            );
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            var minutes = Math.Max(
                1,
                (int)Math.Ceiling((admin.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes)
            );
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                _l["auth.accountLocked", new { minutes }]
            );
        }

        if (admin.Tenant is { IsActive: false } or { IsDeleted: true } or { IsSuspended: true })
        {
            var locKey =
                admin.Tenant.IsSuspended && admin.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Validation(ErrorCodes.AdminCannotImpersonate, _l[locKey]);
        }

        // 2. Extract token data using the shared security service
        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        // ── TARGET-PRIVILEGE CEILING ─────────────────────────────────────────
        //
        // Enforces target privilege ceiling: impersonation mints a token for the
        // target admin, meaning all permissions, scopes, and field-level security
        // resolve to the target's effective identity. A caller cannot choose an
        // identity more privileged than their own.
        //
        // Until this gate, the only checks were "the admin exists", "same tenant"
        // and "is active" — so a tenant admin restricted from `salary` could
        // impersonate an unrestricted colleague and read it. One API call, no exotic
        // preconditions, and it defeated role-level, group-level and custom-field
        // restriction alike because all three read one property.
        //
        // Deliberately NOT the alternative fix (keeping the impersonator's
        // restrictions active during the session): that would split the identity
        // model in two — restrictions from one admin, permissions and scopes from
        // another — and would still leave the real hole open, since an admin who can
        // impersonate someone with broader PERMISSIONS is over-privileged whether or
        // not their fields are masked.
        //
        // The system-protected admin is exempt, for two reasons. It is the
        // break-glass identity and already holds every permission, so the checks
        // below can only ever pass for it — and if the permission cache were
        // degraded, an unexempted check would fail CLOSED and lock the one account
        // that exists to recover from that. Same exemption the field-projection
        // middleware and CustomFieldRestrictionResolver already make.
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var ceilingError = CheckTargetPrivilegeCeiling(admin, tokenData);
            if (ceilingError is not null)
            {
                return ceilingError;
            }
        }

        // 3. Prime the permission cache for the impersonated admin
        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        // 4. Issue impersonation session (8h fixed cap, skips concurrent-session pruning & password-expiry override)
        var impersonatorId = _currentUser.Id;
        var effectiveImpersonatorId = impersonatorId != Guid.Empty ? impersonatorId : (Guid?)null;
        TokenResponse response;
        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueAdminSessionAsync(
                new AdminSessionIssueRequest(
                    Admin: admin,
                    PreloadedAdminWithRoles: admin,
                    ImpersonatorAdminId: effectiveImpersonatorId,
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
            var now = DateTime.UtcNow;
            var accessToken = _jwtService.GenerateAdminToken(
                admin.Id,
                admin.Username,
                tokenData.TenantId,
                tokenData.HierarchyPath,
                impersonatorAdminId: effectiveImpersonatorId
            );
            var refreshTokenValue = _jwtService.GenerateRefreshToken();
            var refreshToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                TenantId = admin.TenantId,
                ImpersonatorAdminId = effectiveImpersonatorId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = now.AddHours(8),
                AbsoluteExpiresAt = now.AddHours(8),
                DeviceInfo = _currentUser.UserAgent ?? "Impersonation",
                IpAddress = _currentUser.IpAddress,
            };
            await _refreshTokenRepository.AddAsync(refreshToken, ct);

            string? subscriptionStatus = null,
                gracePhase = null,
                editionName = null;
            if (admin.TenantId.HasValue)
            {
                var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                    admin.TenantId.Value,
                    ct
                );
                subscriptionStatus = subInfo?.Status;
                gracePhase = subInfo?.GracePhase;
                editionName = subInfo?.EditionName;
            }
            response = new TokenResponse(
                AccessToken: accessToken,
                RefreshToken: refreshTokenValue,
                ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
                SubscriptionStatus: subscriptionStatus,
                GracePhase: gracePhase,
                EditionName: editionName
            );
        }

        // 5. Log Audit Event and persist atomically
        var impersonatorName = _currentUser.Username;
        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "Impersonate",
                EntityType = "Admin",
                EntityId = request.AdminId,
                Metadata =
                    $"{{ \"details\": \"Admin '{impersonatorName}' impersonated '{admin.Username}'\" }}",
                UserId = impersonatorId,
                Username = impersonatorName,
                IsAdmin = _currentUser.IsAdmin,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return response;
    }
}
