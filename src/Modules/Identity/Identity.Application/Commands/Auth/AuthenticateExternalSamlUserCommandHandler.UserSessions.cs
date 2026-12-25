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
/// Final principal dispatch, legacy non-unified user session issuance, and login-attempt auditing helpers
/// for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<Result<SamlAuthResult>> CompleteResolvedSamlPrincipalAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid? adminId,
        Guid? userId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        if (adminId.HasValue)
        {
            if (!provider.EnabledForAdmins)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var resolvedAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId.Value, ct);
            if (resolvedAdmin is not null)
            {
                if (
                    provider.TenantId.HasValue
                    && !needsLink
                    && resolvedAdmin.TenantId != provider.TenantId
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
                        && resolvedAdmin.TenantId != request.TargetTenantId.Value
                    )
                    || !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                        provider.TenantId,
                        resolvedAdmin.TenantId,
                        resolvedAdmin.Tenant,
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

            var adminOutcome = await AuthenticateAdminAsync(
                provider,
                request,
                email,
                adminId.Value,
                matchedLogin,
                needsLink,
                ct,
                resolvedAdmin
            );
            await BindTwoFactorReturnContextIfNeededAsync(
                adminOutcome,
                request.BrowserBindingHash,
                ct
            );
            return adminOutcome;
        }

        if (userId.HasValue)
        {
            if (!provider.EnabledForCustomerAccounts)
            {
                return Result.Failure<SamlAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var userOutcome = await AuthenticateCustomerAccountAsync(
                provider,
                request,
                email,
                userId.Value,
                matchedLogin,
                needsLink,
                ct
            );
            await BindTwoFactorReturnContextIfNeededAsync(
                userOutcome,
                request.BrowserBindingHash,
                ct
            );
            return userOutcome;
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
        CustomerAccountEntity user,
        ExternalLogin? matchedLogin,
        bool needsLink,
        DateTime now,
        CancellationToken ct
    )
    {
        if (user.IsTwoFactorEnabled && !(provider.TrustIdpMfa || request.MfaSatisfied))
        {
            if (needsLink)
                await _unitOfWork.SaveChangesAsync(ct);
            else if (matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            var pendingToken = await _twoFactorTickets.IssueForCustomerAccountAsync(
                user.Id,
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
            user.Id,
            user.Username,
            user.TenantId
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        await _refreshTokenRepository.AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                CustomerAccountId = user.Id,
                TenantId = user.TenantId,
                Token = refreshTokenValue,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7),
                AbsoluteExpiresAt = now.AddDays(7),
                IpAddress = request.IpAddress,
            },
            ct
        );

        user.LastLoginAt = now;
        await _unitOfWork.SaveChangesAsync(ct);

        if (!needsLink && matchedLogin is not null)
            await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

        await TryLogSamlCustomerAccountAttemptAsync(user.Username, true, $"SAML ({provider.Name})");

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
        Guid? adminId,
        Guid? userId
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
            UserId = adminId,
            CustomerAccountId = userId,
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
