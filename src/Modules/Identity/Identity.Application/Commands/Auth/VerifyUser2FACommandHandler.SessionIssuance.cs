using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using UserEntity = global::Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Post-verification session issuance helper for <see cref="VerifyUser2FACommandHandler"/>.
/// </summary>
public sealed partial class VerifyUser2FACommandHandler
{
    private async Task<Result<TokenResponse>> CompleteVerifiedUser2FASessionAsync(
        UserEntity user,
        bool staySignedIn,
        bool isExternalSsoFlow,
        TwoFactorPendingTicket? ticket,
        PostMfaHandoffHelper.ValidatedHandoffOrigin? handoffOrigin,
        CancellationToken ct
    )
    {
        if (_sessionIssuerService is not null)
        {
            var session = await _sessionIssuerService.IssueUserSessionAsync(
                new UserSessionIssueRequest(
                    User: user,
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

            await LogUserLoginAttemptAsync(user.Username, true, null, ct);
            var issuedTokens = session.Value.Tokens with { IsExternalSsoFlow = isExternalSsoFlow };
            return await FinalizeUser2FAResultAsync(issuedTokens, user, ticket, handoffOrigin, ct);
        }

        var fallback = await IssueUser2FAFallbackTokensAsync(user, staySignedIn, ct);
        return await FinalizeUser2FAResultAsync(
            fallback with
            {
                IsExternalSsoFlow = isExternalSsoFlow,
            },
            user,
            ticket,
            handoffOrigin,
            ct
        );
    }
}
