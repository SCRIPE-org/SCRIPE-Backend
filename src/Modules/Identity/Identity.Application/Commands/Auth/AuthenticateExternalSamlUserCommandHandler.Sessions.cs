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
        Guid customerAccountId,
        ExternalLogin? matchedLogin,
        bool needsLink,
        CancellationToken ct
    )
    {
        var customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(customerAccountId, ct);
        if (customerAccount is null || customerAccount.IsDeleted || !customerAccount.IsActive || !customerAccount.IsAccountActivated)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
            );
        }

        if (
            (provider.TenantId.HasValue && customerAccount.TenantId != provider.TenantId.Value)
            || (request.TargetTenantId.HasValue && customerAccount.TenantId != request.TargetTenantId.Value)
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        if (customerAccount.Tenant is null || !customerAccount.Tenant.IsActive || customerAccount.Tenant.IsDeleted)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        if (customerAccount.Tenant is { IsSuspended: true })
        {
            var locKey =
                customerAccount.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey])
            );
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                provider.TenantId,
                customerAccount.TenantId,
                customerAccount.Tenant,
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

        if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd.Value > DateTime.UtcNow)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
                )
            );
        }

        var now = DateTime.UtcNow;
        if (needsLink)
        {
            await _externalLoginRepository.AddAsync(
                NewExternalLogin(provider, request, email, userId: null, customerAccountId: customerAccount.Id),
                ct
            );
        }

        if (_sessionIssuerService is not null)
        {
            var issued = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                new CustomerAccountSessionIssueRequest(
                    CustomerAccount: customerAccount,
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
                    TargetTenantId: customerAccount.TenantId,
                    TargetTenantCode: customerAccount.Tenant?.Code ?? request.TargetTenantCode
                );
            }

            if (!needsLink && matchedLogin is not null)
                await _externalLoginRepository.MarkUsedAsync(matchedLogin.Id, provider.Id, now, ct);

            await TryLogSamlCustomerAccountAttemptAsync(
                customerAccount.Username,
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
                TargetTenantId: customerAccount.TenantId,
                TargetTenantCode: customerAccount.Tenant?.Code ?? request.TargetTenantCode
            );
        }

        return await CompleteLegacySamlCustomerAccountSessionAsync(
            provider,
            request,
            customerAccount,
            matchedLogin,
            needsLink,
            now,
            ct
        );
    }
}
