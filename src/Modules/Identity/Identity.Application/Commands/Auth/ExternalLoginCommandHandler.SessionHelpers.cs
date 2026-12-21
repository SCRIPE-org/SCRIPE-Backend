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
        Identity.Domain.Entities.CustomerAccount user,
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
                    CustomerAccountId = user.Id,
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

        var currentProviders = (AuthProvider)user.Providers;
        if (!currentProviders.HasFlag(externalUser.Provider))
        {
            user.Providers = (int)(currentProviders | externalUser.Provider);
            hasUserMutations = true;
        }

        if (externalUser.EmailVerified && !user.IsEmailVerified)
        {
            user.IsEmailVerified = true;
            hasUserMutations = true;
        }

        if (_sessionIssuerService is not null)
        {
            if (user.IsTwoFactorEnabled && hasUserMutations)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var issued = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: user,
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
                await TryLogExternalAttemptAsync(user.Username, true, $"External ({providerName})");
            }

            return issued.Value.Tokens;
        }

        if (user.IsTwoFactorEnabled)
        {
            if (hasUserMutations)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            var pendingToken = await _pendingTickets.IssueForCustomerAccountAsync(
                user.Id,
                $"user:external:{providerName}",
                staySignedIn: false,
                ct
            );
            return TokenResponse.TwoFactorChallenge(pendingToken);
        }

        user.LastLoginAt = now;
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
                Token = refreshTokenValue,
                CustomerAccountId = user.Id,
                TenantId = user.TenantId,
                ExpiresAt = now.AddDays(7),
                AbsoluteExpiresAt = now.AddDays(7),
                DeviceInfo = request.DeviceInfo,
                IpAddress = request.IpAddress,
                CreatedAt = now,
            },
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);
        await TryLogExternalAttemptAsync(user.Username, true, $"External ({providerName})");

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: JwtExpiryHelper.ComputeAccessExpiresAtUtc(_jwtService, now)
        );
    }

    private Error? ValidateAccountEligibility(Identity.Domain.Entities.CustomerAccount user)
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

        if (user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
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
