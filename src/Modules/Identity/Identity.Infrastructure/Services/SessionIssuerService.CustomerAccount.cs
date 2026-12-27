using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

public sealed partial class SessionIssuerService
{
    /// <inheritdoc />
    public async Task<Result<SessionIssueResult>> IssueCustomerAccountSessionAsync(
        CustomerAccountSessionIssueRequest request,
        CancellationToken ct = default
    )
    {
        var customerAccount = request.CustomerAccount;

        if (
            request.EnforceMfaChallenge
            && customerAccount.IsTwoFactorEnabled
            && !(request.TrustIdpMfa || request.MfaSatisfied)
        )
        {
            var pendingToken = await _twoFactorTickets.IssueForCustomerAccountAsync(
                customerAccount.Id,
                request.TwoFactorSource,
                request.StaySignedIn,
                ct
            );
            return new SessionIssueResult(
                Tokens: TokenResponse.TwoFactorChallenge(pendingToken, request.StaySignedIn),
                IssuedRefreshToken: null,
                UserTokenData: null,
                UsedPendingTicketChallenge: true
            );
        }

        using var rlsScope = BeginPreAuthScope(
            "SessionIssuerService.IssueCustomerAccountSessionAsync"
        );
        var policyTenantId = customerAccount.TenantId != Guid.Empty ? customerAccount.TenantId : (Guid?)null;
        var policy = await _securityPolicyService.GetEffectivePolicyAsync(policyTenantId, ct);
        var issuedAtOffset = request.IssuedAtUtc ?? DateTimeOffset.UtcNow;
        var now = issuedAtOffset.UtcDateTime;

        var effectiveStaySignedIn = request.ReplaceRefreshToken?.StaySignedIn
            ?? request.StaySignedIn;
        var refreshWindowResult = ResolveRefreshWindow(
            policy.Session,
            effectiveStaySignedIn,
            isImpersonation: false,
            request.ReplaceRefreshToken,
            now,
            request.AbsoluteExpiresAtOverride
        );
        if (refreshWindowResult.IsFailure)
        {
            return Result.Failure<SessionIssueResult>(refreshWindowResult.Error);
        }

        var (refreshExpiresAt, absoluteExpiresAt) = refreshWindowResult.Value;
        var mustChangePassword = request.ForceMustChangePasswordFalse
            ? false
            : customerAccount.MustChangePassword;
        var passwordNewlyExpired = false;

        if (
            !mustChangePassword
            && request.CheckPasswordExpiry
            && policy.Password.ExpiryDays is > 0
            && customerAccount.PasswordLastChanged.HasValue
            && now > customerAccount.PasswordLastChanged.Value.AddDays(policy.Password.ExpiryDays.Value)
        )
        {
            mustChangePassword = true;
            passwordNewlyExpired = true;
        }

        // Strict ordering: MustChangePassword completes before RequireMfaEnrollment wall activates.
        var requireMfaEnrollment =
            !mustChangePassword && !customerAccount.IsTwoFactorEnabled && policy.Mfa.Require2FA;

        var accessMinutes = ResolveAccessTokenMinutes(policy.Session);
        var accessToken = _jwtService.GenerateCustomerAccountToken(
            customerAccount.Id,
            customerAccount.Username,
            customerAccount.TenantId,
            mustChangePassword,
            requireMfaEnrollment,
            issuedAtOffset,
            accessMinutes
        );
        var accessExpiresAt = ResolveAccessTokenExpiresAtUtc(issuedAtOffset, accessMinutes);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccount.Id,
            TenantId = customerAccount.TenantId,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
            AbsoluteExpiresAt = absoluteExpiresAt,
            StaySignedIn = effectiveStaySignedIn,
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };

        var persistResult = await PersistSessionMutationsAsync(
            request.ReplaceRefreshToken,
            request.ReplaceReason,
            newRefreshToken,
            syncTrackedPrincipalState: (request.RecordLoginActivity || passwordNewlyExpired)
                ? async txCt =>
                {
                    await _customerAccountRepository.RecordSuccessfulSessionAsync(
                        customerAccount.Id,
                        now,
                        request.RecordLoginActivity,
                        passwordNewlyExpired,
                        txCt
                    );
                }
                : null,
            pruneConcurrentAsync: txCt =>
                PruneConcurrentCustomerAccountSessionsAsync(
                    customerAccount.Id,
                    policy.Session,
                    request.ReplaceRefreshToken is not null,
                    request.EnforceConcurrentSessionLimit,
                    request.IpAddress,
                    accessMinutes,
                    txCt
                ),
            commitUnitOfWork: request.CommitUnitOfWork,
            ct: ct
        );
        if (persistResult.IsFailure)
        {
            return Result.Failure<SessionIssueResult>(persistResult.Error);
        }

        await SessionJtiBindingHelper.TryBindAsync(
            _accountRevocationCache,
            newRefreshToken.Id,
            accessToken,
            TimeSpan.FromMinutes(accessMinutes),
            ct
        );

        if (passwordNewlyExpired)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasswordExpired,
                $"Password expired for customer account '{customerAccount.Username}' — forcing change",
                ct
            );
        }

        var (subscriptionStatus, gracePhase, editionName) = await ResolveSubscriptionMetadataAsync(
            policyTenantId,
            ct
        );

        _logger.LogDebug(
            "Issued customer account session for {CustomerAccountId} (Mcp={Mcp}, MfaEnroll={MfaEnroll}, StaySignedIn={Stay})",
            customerAccount.Id,
            mustChangePassword,
            requireMfaEnrollment,
            effectiveStaySignedIn
        );

        var response = new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: accessExpiresAt,
            Requires2FA: false,
            StaySignedIn: effectiveStaySignedIn,
            MustChangePassword: mustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            RequireMfaEnrollment: requireMfaEnrollment
        );

        return new SessionIssueResult(
            Tokens: response,
            IssuedRefreshToken: newRefreshToken,
            UserTokenData: null,
            UsedPendingTicketChallenge: false
        );
    }
}
