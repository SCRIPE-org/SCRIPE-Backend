using AstraFlow.Mapper;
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
/// Partial implementation of <see cref="RefreshTokenCommandHandler"/>.
/// </summary>
public sealed partial class RefreshTokenCommandHandler
{
    private Error? ValidateExpectedPrincipalType(
        RefreshTokenCommand request,
        Identity.Domain.Entities.RefreshToken token
    )
    {
        if (string.IsNullOrWhiteSpace(request.ExpectedPrincipalType))
            return null;

        var adminMismatch =
            string.Equals(
                request.ExpectedPrincipalType,
                "admin",
                StringComparison.OrdinalIgnoreCase
            ) && !token.AdminId.HasValue;
        var userMismatch =
            string.Equals(request.ExpectedPrincipalType, "user", StringComparison.OrdinalIgnoreCase)
            && !token.UserId.HasValue;

        return adminMismatch || userMismatch
            ? Error.Forbidden("CROSS_PORTAL_PRINCIPAL_MISMATCH", _l["auth.invalidCredentials"])
            : null;
    }

    /// <summary>
    /// Validates an admin's tenant/account health, primes permission caches, and issues a fresh access token.
    /// </summary>
    private async Task<
        Result<(
            string AccessToken,
            bool MustChangePassword,
            string? SubscriptionStatus,
            string? GracePhase,
            string? EditionName,
            Identity.Application.DTOs.Admin.AdminResponse UserProfile
        )>
    > BuildAdminRefreshSessionAsync(
        Guid adminId,
        Guid? impersonatorAdminId,
        string? requestOrigin,
        CancellationToken ct
    )
    {
        var mustChangePassword = false;
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var targetHealth = ValidateAdminSessionEligibility(admin);
        if (targetHealth.IsFailure)
            return targetHealth.Error;

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                requestOrigin,
                admin.TenantId,
                admin.Tenant?.Code,
                isAdmin: true,
                ct
            );
            if (originError is not null)
                return originError;
        }

        if (impersonatorAdminId.HasValue)
        {
            var impersonator = await _adminRepository.GetWithRolesAsync(
                impersonatorAdminId.Value,
                ct
            );
            if (impersonator == null)
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

            var impersonatorHealth = ValidateAdminSessionEligibility(impersonator);
            if (impersonatorHealth.IsFailure)
                return impersonatorHealth.Error;
        }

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
        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword,
            impersonatorAdminId
        );

        // Capture mustChangePassword from the already-loaded admin
        mustChangePassword = admin.MustChangePassword;

        // Map fresh UserProfile for returning in TokenResponse
        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(admin);
        var restrictedFields =
            tokenData.RestrictedFields.Count > 0 ? tokenData.RestrictedFields : null;
        userProfile = userProfile with
        {
            Permissions = tokenData.Permissions,
            RestrictedFields =
                restrictedFields != null && restrictedFields.Count > 0
                    ? new Dictionary<string, List<string>>(restrictedFields)
                    : userProfile.RestrictedFields,
        };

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

        return (
            accessToken,
            mustChangePassword,
            subscriptionStatus,
            gracePhase,
            editionName,
            userProfile
        );
    }

    private Result ValidateAdminSessionEligibility(Identity.Domain.Entities.Admin admin)
    {
        if (admin.TenantId.HasValue && admin.Tenant is { } tenant)
        {
            if (!tenant.IsActive || tenant.IsDeleted)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantDeactivated"]
                );
            }

            if (tenant.IsSuspended)
            {
                var isCanceled = tenant.SuspensionType == "Canceled";
                var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }

        if (!admin.IsActive || admin.IsDeleted || !admin.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        return Result.Success();
    }

    /// <summary>
    /// Validates an end user's active status and issues a fresh access token.
    /// </summary>
    private async Task<Result<string>> BuildUserRefreshSessionAsync(
        Guid userId,
        string? requestOrigin,
        CancellationToken ct
    )
    {
        var user =
            await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct)
            ?? await _userRepository.GetByIdAsync(userId, ct);
        if (user == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                requestOrigin,
                user.TenantId,
                user.Tenant?.Code,
                isAdmin: false,
                ct
            );
            if (originError is not null)
                return originError;
        }

        if (!user.IsActive || user.IsDeleted || !user.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        if (user.Tenant is not null)
        {
            if (!user.Tenant.IsActive || user.Tenant.IsDeleted)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantDeactivated"]
                );
            }

            if (user.Tenant.IsSuspended)
            {
                var locKey =
                    user.Tenant.SuspensionType == "Canceled"
                        ? "auth.tenantCanceled"
                        : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }
        else if (
            _tenantRepository is not null
            && !await _tenantRepository.IsActiveTenantAsync(user.TenantId, ct)
        )
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, user.TenantId);

        return accessToken;
    }
}
