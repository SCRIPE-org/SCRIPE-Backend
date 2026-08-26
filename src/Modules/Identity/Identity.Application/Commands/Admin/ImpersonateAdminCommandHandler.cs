using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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
public sealed class ImpersonateAdminCommandHandler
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
        ILocalizer localizer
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
    }

    public async Task<Result<TokenResponse>> Handle(
        ImpersonateAdminCommand request,
        CancellationToken ct
    )
    {
        // 1. Validate Target Admin
        var decryptedIdOrNull = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedIdOrNull is null)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId", new { entity = _l.Entity("admin") }]);
        }
        var decryptedId = decryptedIdOrNull.Value;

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

        if (!admin.IsActive)
        {
            return Error.Validation(
                ErrorCodes.AdminCannotImpersonate,
                _l["admin.cannotImpersonateInactive"]
            );
        }

        // 2. Extract token data using the shared security service
        var tokenData = _adminSecurityService.ExtractTokenData(admin);

        // ── TARGET-PRIVILEGE CEILING ─────────────────────────────────────────
        //
        // Closes the P0 recorded in reports/SCRIPE_Impersonation_FLS_Bypass_Finding.md.
        //
        // Impersonation mints a token for the TARGET and nothing else, so every
        // authorization surface — permissions, scopes, and field-level security —
        // resolves to the target's own set for the duration. That effective-identity
        // model is correct and is NOT changed here. What was missing is the other
        // half of the contract it depends on: effective identity is only a security
        // boundary if you cannot choose an identity more privileged than your own.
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

        // 4. Generate lean JWT (identity claims only)
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath
        );

        // 5. Generate refresh token and persist
        var refreshTokenValue = _jwtService.GenerateRefreshToken();
        var impersonatorId = _currentUser.Id;

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            ImpersonatorAdminId = impersonatorId != Guid.Empty ? impersonatorId : null,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(8), // Shorter expiry for impersonation
            DeviceInfo = _currentUser.UserAgent ?? "Impersonation",
            IpAddress = _currentUser.IpAddress,
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        // 6. Log Audit Event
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

        // Query subscription status for the impersonated admin's tenant
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;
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

        // 7. Return full TokenResponse for CookieAuthMiddleware
        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName
        );
    }

    /// <summary>
    /// Refuses impersonation of a target more privileged than the caller. Returns null
    /// when the target is within the caller's own ceiling.
    ///
    /// Three independent checks, in order of how directly they close the recorded
    /// bypass. Each is a separate condition on purpose: a single combined predicate
    /// would make it impossible to tell from a failing test WHICH invariant broke.
    /// </summary>
    private Error? CheckTargetPrivilegeCeiling(
        Identity.Domain.Entities.Admin target,
        TokenGenerationModel tokenData
    )
    {
        // (1) A non-super-admin may never impersonate a super admin. Checked first and
        // separately from the permission comparison below, rather than relying on it:
        // if a super admin's role grants were ever incomplete, the set comparison
        // could pass while this obviously should not.
        if (target.IsSuperAdmin && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.PermissionEscalation,
                _l["admin.cannotImpersonateHigherPrivilege"]
            );
        }

        // (2) The target must hold no permission the caller lacks.
        //
        // Compared as exact codes, which is correct here because this codebase stores
        // permissions EXPANDED — `CurrentUserService.HasPermission` is a plain set
        // membership test and there is no wildcard grant anywhere in the permission
        // data (verified: the only "*" literals in Identity belong to LoginTheme
        // layouts). A future wildcard scheme would have to revisit this comparison,
        // which is why the reasoning is recorded rather than left implicit.
        //
        // This is the check that actually closes the bypass, because a broader
        // permission set is what makes a target worth impersonating.
        var callerPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (tokenData.Permissions.Any(permission => !callerPermissions.Contains(permission)))
        {
            return Error.Forbidden(
                ErrorCodes.PermissionEscalation,
                _l["admin.cannotImpersonateHigherPrivilege"]
            );
        }

        // (3) The target must be at least as restricted as the caller, field for field.
        //
        // Permissions and field restrictions are independent axes: two admins can hold
        // an identical permission set while one is restricted from `salary` and the
        // other is not. Check (2) passes in that case, and it is exactly the scenario
        // the finding describes — so this check is what makes the fix complete rather
        // than merely narrower.
        //
        // Case-insensitive, matching every other comparison of these hand-typed names
        // (the response middleware, the authorization filter, and
        // CustomFieldRestrictionResolver all use OrdinalIgnoreCase).
        var callerRestrictions = _currentUser.RestrictedFields;
        if (callerRestrictions is not null)
        {
            foreach (var (resource, callerFields) in callerRestrictions)
            {
                if (callerFields is null || callerFields.Count == 0)
                {
                    continue;
                }

                var targetFields =
                    tokenData.RestrictedFields is not null
                    && tokenData.RestrictedFields.TryGetValue(resource, out var found)
                    && found is not null
                        ? found.ToHashSet(StringComparer.OrdinalIgnoreCase)
                        : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (callerFields.Any(field => !targetFields.Contains(field)))
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        _l["admin.cannotImpersonateHigherPrivilege"]
                    );
                }
            }
        }

        return null;
    }
}
