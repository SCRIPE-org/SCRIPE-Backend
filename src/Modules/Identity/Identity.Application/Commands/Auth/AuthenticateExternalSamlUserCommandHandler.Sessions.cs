using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Customer account session completion for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<Result<SamlAuthResult>> AuthenticateCustomerAccountAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid userId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        var user = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(userId, ct);
        if (user is null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (
            (provider.TenantId.HasValue && user.TenantId != provider.TenantId.Value)
            || (request.TargetTenantId.HasValue && user.TenantId != request.TargetTenantId.Value)
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        if (user.Tenant is null || !user.Tenant.IsActive || user.Tenant.IsDeleted)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        if (user.Tenant is { IsSuspended: true })
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                provider.TenantId,
                user.TenantId,
                user.Tenant,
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

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                )
            );
        }

        var now = DateTime.UtcNow;
        if (needsLink)
        {
            await _externalLoginRepository.AddAsync(
                NewExternalLogin(provider, request, email, adminId: null, userId: user.Id),
                ct
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: user,
                    StaySignedIn: request.StaySignedIn,
                    IpAddress: request.IpAddress,
                    EnforceMfaChallenge: true,
                    TrustIdpMfa: provider.TrustIdpMfa,
                    MfaSatisfied: request.MfaSatisfied,
                    TwoFactorSource: TwoFactorSource,
                    CheckPasswordExpiry: true,
                    CommitUnitOfWork: true,
                    RecordLoginActivity: true
                ),
                ct
            );
            if (issued.IsFailure)
            {
                return Result.Failure<SamlAuthResult>(issued.Error);
            }

            var tokens = issued.Value.Tokens;
            if (tokens.Requires2FA)
            {
                if (needsLink)
                    await _unitOfWork.SaveChangesAsync(ct);
                else if (matchedLogin is not null)
                    await _externalLoginRepository.MarkUsedAsync(
                        matchedLogin.Id,
                        provider.Id,
                        now,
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
                    TwoFactorPendingToken: tokens.TwoFactorPendingToken,
                    ExpiresAt: DateTime.MinValue,
                    StaySignedIn: request.StaySignedIn,
                    Email: email,
                    ProviderName: provider.Name,
                    ProviderKey: request.Subject,
                    IdentityProviderId: provider.Id.ToString("D"),
                    ReturnOrigin: request.ReturnOrigin,
                    ReturnPath: request.ReturnPath,
                    TargetTenantId: user.TenantId,
                    TargetTenantCode: user.Tenant?.Code ?? request.TargetTenantCode
                );
            }

            if (!needsLink && matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            await TryLogSamlCustomerAccountAttemptAsync(
                user.Username,
                true,
                $"SAML ({provider.Name})"
            );

            return new SamlAuthResult(
                AccessToken: tokens.AccessToken ?? string.Empty,
                RefreshToken: tokens.RefreshToken ?? string.Empty,
                Type: AccountPrincipalTypes.CustomerAccount,
                SubscriptionStatus: null,
                GracePhase: null,
                EditionName: null,
                ExpiresAt: tokens.ExpiresAt,
                MustChangePassword: tokens.MustChangePassword,
                StaySignedIn: tokens.StaySignedIn,
                RequireMfaEnrollment: tokens.RequireMfaEnrollment,
                Email: email,
                ProviderName: provider.Name,
                ProviderKey: request.Subject,
                IdentityProviderId: provider.Id.ToString("D"),
                ReturnOrigin: request.ReturnOrigin,
                ReturnPath: request.ReturnPath,
                TargetTenantId: user.TenantId,
                TargetTenantCode: user.Tenant?.Code ?? request.TargetTenantCode
            );
        }

        return await CompleteLegacySamlCustomerAccountSessionAsync(
            provider,
            request,
            user,
            matchedLogin,
            needsLink,
            now,
            ct
        );
    }
}
