using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Post-MFA cross-origin handoff bridging helpers for <see cref="VerifyCustomerAccount2FACommandHandler"/>.
/// </summary>
public sealed partial class VerifyCustomerAccount2FACommandHandler
{
    private async Task<
        Result<PostMfaHandoffHelper.ValidatedHandoffOrigin?>
    > ValidateHandoffOriginAsync(
        VerifyCustomerAccount2FACommand request,
        bool isPendingPath,
        TwoFactorPendingTicket? ticket,
        CustomerAccountEntity user,
        CancellationToken ct
    )
    {
        if (_authOriginPolicyEvaluator is not null)
        {
            var originError =
                await _authOriginPolicyEvaluator.ValidateCustomerAccountLoginOriginAsync(
                    request.RequestOrigin,
                    user.TenantId,
                    user.Tenant?.Code,
                    ct
                );
            if (originError is not null)
                return originError;
        }

        return await PostMfaHandoffHelper.ValidateForPrincipalAsync(
            request.ReturnOrigin,
            request.ReturnPath,
            isPendingPath,
            user.TenantId,
            user.Tenant?.Code,
            _federationOptions?.Value,
            _handoffStore,
            _redirectUriValidator,
            _tenantDomainRepository,
            ct,
            ticket,
            _tenancySettings?.Value
        );
    }

    private async Task<TokenResponse> FinalizeCustomerAccount2FAResultAsync(
        TokenResponse directResult,
        CustomerAccountEntity user,
        TwoFactorPendingTicket? ticket,
        PostMfaHandoffHelper.ValidatedHandoffOrigin? handoffOrigin,
        CancellationToken ct
    )
    {
        if (handoffOrigin is null || _handoffStore is null)
            return directResult;

        var handle = await PostMfaHandoffHelper.CreatePostMfaHandoffAsync(
            _handoffStore,
            handoffOrigin,
            new PostMfaHandoffHelper.HandoffSessionPayload(
                Protocol: ticket?.Source ?? "oidc",
                PrincipalType: AccountPrincipalTypes.CustomerAccount,
                TenantId: user.TenantId,
                TenantCode: user.Tenant?.Code,
                Email: user.Email,
                AccessToken: directResult.AccessToken,
                RefreshToken: directResult.RefreshToken,
                ExpiresAt: directResult.ExpiresAt,
                StaySignedIn: directResult.StaySignedIn,
                MustChangePassword: directResult.MustChangePassword,
                RequireMfaEnrollment: directResult.RequireMfaEnrollment,
                BrowserBindingHash: ticket?.BrowserBindingHash
            ),
            ct
        );

        return directResult with
        {
            AccessToken = string.Empty,
            RefreshToken = string.Empty,
            HandoffCode = handle.Code,
            HandoffState = handle.State,
            ReturnOrigin = handoffOrigin.Origin,
            ReturnPath = handoffOrigin.ReturnPath,
        };
    }

    private Error? ValidateCustomerAccountEligibility(CustomerAccountEntity user)
    {
        if (user.Tenant is not null && user.Tenant.IsSuspended)
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (user.Tenant is not null && (!user.Tenant.IsActive || user.Tenant.IsDeleted))
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        if (!user.IsActive || !user.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        return null;
    }

    private static void SyncFreshCustomerAccountState(
        CustomerAccountEntity user,
        CustomerAccountEntity? freshUser
    )
    {
        if (freshUser is null || ReferenceEquals(freshUser, user))
            return;

        user.IsTwoFactorEnabled = freshUser.IsTwoFactorEnabled;
        user.TwoFactorSecret = freshUser.TwoFactorSecret;
        user.BackupCodesJson = freshUser.BackupCodesJson;
        user.LastTwoFactorCodeUsed = freshUser.LastTwoFactorCodeUsed;
        user.LastTwoFactorCodeUsedAt = freshUser.LastTwoFactorCodeUsedAt;
        user.FailedLoginAttempts = freshUser.FailedLoginAttempts;
        user.LockoutEnd = freshUser.LockoutEnd;
    }
}
