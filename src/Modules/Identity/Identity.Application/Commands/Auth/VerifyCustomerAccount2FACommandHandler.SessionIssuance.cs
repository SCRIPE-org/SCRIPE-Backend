using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using CustomerAccountEntity = global::Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Post-verification session issuance helper for <see cref="VerifyCustomerAccount2FACommandHandler"/>.
/// </summary>
public sealed partial class VerifyCustomerAccount2FACommandHandler
{
    private async Task<Result<TokenResponse>> CompleteVerifiedCustomerAccount2FASessionAsync(
        CustomerAccountEntity customerAccount,
        bool staySignedIn,
        bool isExternalSsoFlow,
        TwoFactorPendingTicket? ticket,
        PostMfaHandoffHelper.ValidatedHandoffOrigin? handoffOrigin,
        CancellationToken ct
    )
    {
        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: customerAccount,
                    StaySignedIn: staySignedIn,
                    DeviceInfo: _currentUser.UserAgent ?? "2FA Verified Device",
                    IpAddress: _currentUser.IpAddress,
                    EnforceMfaChallenge: false,
                    TrustIdpMfa: true,
                    MfaSatisfied: true,
                    CheckPasswordExpiry: true,
                    EnforceConcurrentSessionLimit: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (session.IsFailure)
                return session.Error;

            await LogCustomerAccountLoginAttemptAsync(customerAccount.Username, true, null, ct);
            var issuedTokens = session.Value.Tokens with { IsExternalSsoFlow = isExternalSsoFlow };
            return await FinalizeCustomerAccount2FAResultAsync(
                issuedTokens,
                customerAccount,
                ticket,
                handoffOrigin,
                ct
            );
        }

        var fallback = await IssueCustomerAccount2FAFallbackTokensAsync(customerAccount, staySignedIn, ct);
        return await FinalizeCustomerAccount2FAResultAsync(
            fallback with
            {
                IsExternalSsoFlow = isExternalSsoFlow,
            },
            customerAccount,
            ticket,
            handoffOrigin,
            ct
        );
    }
}
