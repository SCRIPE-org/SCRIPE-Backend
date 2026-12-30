using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Final principal dispatch, legacy non-unified customer account session issuance, and login-attempt auditing helpers
/// for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<Result<SamlAuthResult>> CompleteResolvedSamlPrincipalAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid? userId,
        Guid? customerAccountId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        if (userId.HasValue)
        {
            if (!provider.EnabledForOperationalUsers)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var resolvedUser = await _userRepository.GetByIdIgnoreFiltersAsync(userId.Value, ct);
            if (resolvedUser is not null)
            {
                if (
                    provider.TenantId.HasValue
                    && !needsLink
                    && resolvedUser.TenantId != provider.TenantId
                )
                {
                    return Result.Failure<SamlAuthResult>(
                        Error.Unauthorized(
                            ErrorCodes.InvalidCredentials,
                            _l["sso.invalidExternalLogin"]
                        )
                    );
                }

                if (
                    (
                        request.TargetTenantId.HasValue
                        && resolvedUser.TenantId != request.TargetTenantId.Value
                    )
                    || !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                        provider.TenantId,
                        resolvedUser.TenantId,
                        resolvedUser.Tenant,
                        _tenantRepository,
                        ct,
                        provider.Slug,
                        _idpRepository
                    )
                )
                {
                    return Result.Failure<SamlAuthResult>(
                        Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                    );
                }
            }

            var userOutcome = await AuthenticateUserAsync(
                provider,
                request,
                email,
                userId.Value,
                matchedLogin,
                needsLink,
                ct,
                resolvedUser
            );
            await BindTwoFactorReturnContextIfNeededAsync(
                userOutcome,
                request.BrowserBindingHash,
                ct
            );
            return userOutcome;
        }

        if (customerAccountId.HasValue)
        {
            if (!provider.EnabledForCustomerAccounts)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var customerAccountOutcome = await AuthenticateCustomerAccountAsync(
                provider,
                request,
                email,
                customerAccountId.Value,
                matchedLogin,
                needsLink,
                ct
            );
            await BindTwoFactorReturnContextIfNeededAsync(
                customerAccountOutcome,
                request.BrowserBindingHash,
                ct
            );
            return customerAccountOutcome;
        }

        return Result.Failure<SamlAuthResult>(
            Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
        );
    }

    private async Task BindTwoFactorReturnContextIfNeededAsync(
        Result<SamlAuthResult> outcome,
        string? browserBindingHash,
        CancellationToken ct
    )
    {
        if (
            outcome.IsSuccess
            && outcome.Value.Requires2FA
            && !string.IsNullOrWhiteSpace(outcome.Value.TwoFactorPendingToken)
            && (
                !string.IsNullOrWhiteSpace(outcome.Value.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(browserBindingHash)
            )
        )
        {
            await _twoFactorTickets.BindReturnContextAsync(
                outcome.Value.TwoFactorPendingToken,
                outcome.Value.ReturnOrigin,
                ReturnPathSanitizer.Sanitize(outcome.Value.ReturnPath, "/"),
                browserBindingHash,
                ct
            );
        }
    }

    private async Task<SamlAuthResult> CompleteLegacySamlCustomerAccountSessionAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        CustomerAccountEntity customerAccount,
        ExternalLogin? matchedLogin,
        bool needsLink,
        DateTime now,
        CancellationToken ct
    )
    {
        if (customerAccount.IsTwoFactorEnabled && !(provider.TrustIdpMfa || request.MfaSatisfied))
        {
            if (needsLink)
                await _unitOfWork.SaveChangesAsync(ct);
            else if (matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            var pendingToken = await _twoFactorTickets.IssueForCustomerAccountAsync(
                customerAccount.Id,
                TwoFactorSource,
                staySignedIn: request.StaySignedIn,
                ct
            );
            return new SamlAuthResult(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                Type: AccountPrincipalTypes.CustomerAccount,
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null,
                Requires2FA: true,
                TwoFactorPendingToken: pendingToken,
                ExpiresAt: DateTime.MinValue,
                StaySignedIn: request.StaySignedIn
            );
        }

        var accessToken = _jwtService.GenerateCustomerAccountToken(
            customerAccount.Id,
            customerAccount.Username,
            customerAccount.TenantId
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                CustomerAccountId = customerAccount.Id,
                TenantId = customerAccount.TenantId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7),
                AbsoluteExpiresAt = now.AddDays(7),
                IpAddress = request.IpAddress,
            },
            ct
        );

        customerAccount.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);

        if (!needsLink && matchedLogin is not null)
            await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

        await TryLogSamlCustomerAccountAttemptAsync(customerAccount.Username, true, $"SAML ({provider.Name})");

        return new SamlAuthResult(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            Type: AccountPrincipalTypes.CustomerAccount,
            SubscriptionStatus: null,
            GracePhase: null,
            EditionName: null,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now),
            StaySignedIn: request.StaySignedIn
        );
    }

    private async Task TryLogSamlCustomerAccountAttemptAsync(
        string identifier,
        bool success,
        string reason
    )
    {
        if (_auditService is null)
            return;
        try
        {
            await _auditService.LogLoginAttemptAsync(
                identifier,
                success,
                false,
                reason,
                CancellationToken.None
            );
        }
        catch { }
    }

    private static ExternalLogin NewExternalLogin(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid? userId,
        Guid? customerAccountId
    )
    {
        var now = DateTime.UtcNow;
        return new ExternalLogin
        {
            Id = Guid.NewGuid(),
            ProviderName = provider.Slug,
            IdentityProviderId = provider.Id,
            ProviderKey = request.Subject,
            Email = email,
            DisplayName = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name,
            UserId = userId,
            CustomerAccountId = customerAccountId,
            LinkedAt = now,
            LastUsedAt = now,
        };
    }

    private Result<SamlAuthResult> NoLinkedAccount() =>
        Result.Failure<SamlAuthResult>(
            Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
        );

    private static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@');
        return at > 0 && at < trimmed.Length - 1 && trimmed.IndexOf('@', at + 1) < 0
            ? trimmed
            : null;
    }
}
