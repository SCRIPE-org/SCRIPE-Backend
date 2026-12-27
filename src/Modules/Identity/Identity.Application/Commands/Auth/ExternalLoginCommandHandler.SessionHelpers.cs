using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.Auth;

public sealed partial class ExternalLoginCommandHandler
{
    private async Task<Result<TokenResponse>> IssueExternalSessionAsync(
        Identity.Domain.Entities.CustomerAccount customerAccount,
        ExternalUserInfo externalUser,
        string providerName,
        bool shouldCreateLink,
        ExternalLoginCommand request,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var hasUserMutations = false;

        if (shouldCreateLink)
        {
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccount.Id,
                    ProviderName = providerName,
                    ProviderKey = externalUser.ProviderId,
                    Email = externalUser.Email,
                    DisplayName = BuildDisplayName(externalUser.FirstName, externalUser.LastName),
                    IdentityProviderId = null,
                    LinkedAt = now,
                    LastUsedAt = now,
                },
                ct
            );
            hasUserMutations = true;
        }

        var currentProviders = (AuthProvider)customerAccount.Providers;
        if (!currentProviders.HasFlag(externalUser.Provider))
        {
            customerAccount.Providers = (int)(currentProviders | externalUser.Provider);
            hasUserMutations = true;
        }

        if (externalUser.EmailVerified && !customerAccount.IsEmailVerified)
        {
            customerAccount.IsEmailVerified = true;
            hasUserMutations = true;
        }

        if (_sessionIssuerService is not null)
        {
            if (customerAccount.IsTwoFactorEnabled && hasUserMutations)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var issued = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: customerAccount,
                    StaySignedIn: false,
                    DeviceInfo: request.DeviceInfo,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TwoFactorSource: $"user:external:{providerName}",
                    CheckPasswordExpiry: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<TokenResponse>(issued.Error);
            }

            if (!issued.Value.Tokens.Requires2FA)
            {
                await TryLogExternalAttemptAsync(customerAccount.Username, true, $"External ({providerName})");
            }

            return issued.Value.Tokens;
        }

        if (customerAccount.IsTwoFactorEnabled)
        {
            if (hasUserMutations)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var pendingToken = await _pendingTickets.IssueForCustomerAccountAsync(
                customerAccount.Id,
                $"user:external:{providerName}",
                staySignedIn: false,
                ct
            );
            return TokenResponse.TwoFactorChallenge(pendingToken);
        }

        customerAccount.LastLoginAt = now;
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
                Token = refreshTokenValue,
                CustomerAccountId = customerAccount.Id,
                TenantId = customerAccount.TenantId,
                ExpiresAt = now.AddDays(7),
                AbsoluteExpiresAt = now.AddDays(7),
                DeviceInfo = request.DeviceInfo,
                IpAddress = request.IpAddress,
                CreatedAt = now,
            },
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);
        await TryLogExternalAttemptAsync(customerAccount.Username, true, $"External ({providerName})");

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now)
        );
    }

    private Error? ValidateAccountEligibility(Identity.Domain.Entities.CustomerAccount customerAccount)
    {
        if (customerAccount.Tenant is not null && customerAccount.Tenant.IsSuspended)
        {
            var locKey =
                customerAccount.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (customerAccount.Tenant is not null && (!customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted))
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        if (customerAccount.IsDeleted || !customerAccount.IsActive || !customerAccount.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
            );
        }

        return null;
    }

    private async Task TryLogExternalAttemptAsync(string identifier, bool success, string reason)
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

    private static string? BuildDisplayName(string? firstName, string? lastName)
    {
        var combined = string.Join(
            " ",
            new[] { firstName, lastName }.Where(p => !string.IsNullOrWhiteSpace(p))
        );
        return string.IsNullOrWhiteSpace(combined) ? null : combined;
    }
}
