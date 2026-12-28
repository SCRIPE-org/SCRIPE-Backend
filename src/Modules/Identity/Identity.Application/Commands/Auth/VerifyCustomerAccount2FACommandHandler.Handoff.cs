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
        CustomerAccountEntity customerAccount,
        CancellationToken ct
    )
    {
        if (_authOriginPolicyEvaluator is not null)
        {
            var originError =
                await _authOriginPolicyEvaluator.ValidateCustomerAccountLoginOriginAsync(
                    request.RequestOrigin,
                    customerAccount.TenantId,
                    customerAccount.Tenant?.Code,
                    ct
                );
            if (originError is not null)
                return originError;
        }

        return await PostMfaHandoffHelper.ValidateForPrincipalAsync(
            request.ReturnOrigin,
            request.ReturnPath,
            isPendingPath,
            customerAccount.TenantId,
            customerAccount.Tenant?.Code,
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
        CustomerAccountEntity customerAccount,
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
                TenantId: customerAccount.TenantId,
                TenantCode: customerAccount.Tenant?.Code,
                Email: customerAccount.Email,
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

    private static bool HasConflictingIdentifier(
        CustomerAccountEntity? customerAccount,
        string? identifier
    ) =>
        customerAccount is not null
        && !string.IsNullOrWhiteSpace(identifier)
        && !string.Equals(identifier, customerAccount.Username, StringComparison.OrdinalIgnoreCase)
        && !string.Equals(identifier, customerAccount.Email, StringComparison.OrdinalIgnoreCase);

    private Error? ValidateCustomerAccountEligibility(CustomerAccountEntity customerAccount)
    {
        if (customerAccount.Tenant is not null && customerAccount.Tenant.IsSuspended)
        {
            var locKey =
                customerAccount.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (
            customerAccount.Tenant is not null
            && (!customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
        )
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        if (!customerAccount.IsActive || !customerAccount.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                    _l,
                    customerAccount.LockoutEnd
                )
            );
        }

        return null;
    }

    private static void SyncFreshCustomerAccountState(
        CustomerAccountEntity customerAccount,
        CustomerAccountEntity? freshCustomerAccount
    )
    {
        if (freshCustomerAccount is null || ReferenceEquals(freshCustomerAccount, customerAccount))
            return;

        customerAccount.IsTwoFactorEnabled = freshCustomerAccount.IsTwoFactorEnabled;
        customerAccount.TwoFactorSecret = freshCustomerAccount.TwoFactorSecret;
        customerAccount.BackupCodesJson = freshCustomerAccount.BackupCodesJson;
        customerAccount.LastTwoFactorCodeUsed = freshCustomerAccount.LastTwoFactorCodeUsed;
        customerAccount.LastTwoFactorCodeUsedAt = freshCustomerAccount.LastTwoFactorCodeUsedAt;
        customerAccount.FailedLoginAttempts = freshCustomerAccount.FailedLoginAttempts;
        customerAccount.LockoutEnd = freshCustomerAccount.LockoutEnd;
    }
}
