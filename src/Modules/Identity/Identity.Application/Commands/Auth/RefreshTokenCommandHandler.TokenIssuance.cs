using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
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
        var matches = request.ExpectedPrincipalType switch
        {
            AccountPrincipalTypes.User => token.UserId.HasValue
                && !token.CustomerAccountId.HasValue,
            AccountPrincipalTypes.CustomerAccount => token.CustomerAccountId.HasValue
                && !token.UserId.HasValue,
            _ => false,
        };

        return !matches
            ? Error.Forbidden("CROSS_PORTAL_PRINCIPAL_MISMATCH", _l["auth.invalidCredentials"])
            : null;
    }

    /// <summary>
    /// Validates a user's tenant/account health, primes permission caches, and issues a fresh access token.
    /// </summary>
    private async Task<
        Result<(
            string AccessToken,
            bool MustChangePassword,
            string? SubscriptionStatus,
            string? GracePhase,
            string? EditionName,
            Identity.Application.DTOs.User.UserResponse UserProfile
        )>
    > BuildUserRefreshSessionAsync(
        Guid userId,
        Guid? impersonatorUserId,
        string? requestOrigin,
        CancellationToken ct
    )
    {
        var mustChangePassword = false;
        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        var operationalUser = await _userRepository.GetWithRolesAsync(userId, ct);
        if (operationalUser == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("user"));

        var targetHealth = ValidateUserSessionEligibility(operationalUser);
        if (targetHealth.IsFailure)
            return targetHealth.Error;

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                requestOrigin,
                operationalUser.TenantId,
                operationalUser.Tenant?.Code,
                isOperationalUser: true,
                ct
            );
            if (originError is not null)
                return originError;
        }

        if (impersonatorUserId.HasValue)
        {
            var impersonator = await _userRepository.GetWithRolesAsync(
                impersonatorUserId.Value,
                ct
            );
            if (impersonator == null)
                return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

            var impersonatorHealth = ValidateUserSessionEligibility(impersonator);
            if (impersonatorHealth.IsFailure)
                return impersonatorHealth.Error;
        }

        // Extract security data and refresh the cache
        var tokenData = _userSecurityService.ExtractTokenData(operationalUser);

        // Re-prime the cache with fresh data from DB
        _permissionCache.PrimeCache(
            operationalUser.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedUser
        );

        // Generate lean JWT (identity claims only)
        var accessToken = _jwtService.GenerateUserToken(
            operationalUser.Id,
            operationalUser.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            operationalUser.MustChangePassword,
            impersonatorUserId
        );

        // Capture mustChangePassword from the already-loaded user
        mustChangePassword = operationalUser.MustChangePassword;

        // Map fresh UserProfile for returning in TokenResponse
        var userProfile = _mapper.Map<Identity.Application.DTOs.User.UserResponse>(operationalUser);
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

        // Query subscription status — reuse the user already loaded above, no second DB call
        if (operationalUser.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                operationalUser.TenantId.Value,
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

    private Result ValidateUserSessionEligibility(Identity.Domain.Entities.User operationalUser)
    {
        if (operationalUser.TenantId.HasValue && operationalUser.Tenant is { } tenant)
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

        if (!operationalUser.IsActive || operationalUser.IsDeleted || !operationalUser.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (operationalUser.LockoutEnd.HasValue && operationalUser.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, operationalUser.LockoutEnd)
            );
        }

        return Result.Success();
    }

    /// <summary>
    /// Validates customer account eligibility and issues a fresh access token.
    /// </summary>
    private async Task<Result<string>> BuildCustomerAccountRefreshSessionAsync(
        Guid customerAccountId,
        string? requestOrigin,
        CancellationToken ct
    )
    {
        var customerAccount =
            await _customerAccountRepository.GetByIdIgnoreFiltersAsync(customerAccountId, ct)
            ?? await _customerAccountRepository.GetByIdAsync(customerAccountId, ct);
        if (customerAccount == null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("customerAccount"));

        if (_authOriginPolicyEvaluator is not null)
        {
            var originError = await _authOriginPolicyEvaluator.ValidateRefreshOriginAsync(
                requestOrigin,
                customerAccount.TenantId,
                customerAccount.Tenant?.Code,
                isOperationalUser: false,
                ct
            );
            if (originError is not null)
                return originError;
        }

        if (!customerAccount.IsActive || customerAccount.IsDeleted || !customerAccount.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
            );
        }

        if (customerAccount.Tenant is not null)
        {
            if (!customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantDeactivated"]
                );
            }

            if (customerAccount.Tenant.IsSuspended)
            {
                var locKey =
                    customerAccount.Tenant.SuspensionType == "Canceled"
                        ? "auth.tenantCanceled"
                        : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }
        else if (
            _tenantRepository is not null
            && !await _tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, ct)
        )
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        var accessToken = _jwtService.GenerateCustomerAccountToken(
            customerAccount.Id,
            customerAccount.Username,
            customerAccount.TenantId
        );

        return accessToken;
    }
}
