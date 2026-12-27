using System.Text.Json;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using DomainUser = Identity.Domain.Entities.User;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Live principal eligibility, tenant health enforcement, and authenticated deferred external-link
/// persistence for <see cref="RedeemExternalAuthHandoffCommandHandler"/>.
/// </summary>
public sealed partial class RedeemExternalAuthHandoffCommandHandler
{
    private async Task<Result<ExternalAuthHandoffResultDto>> RedeemLinkAsync(
        ExternalAuthHandoffTicket ticket,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.IsAuthenticated
            || _currentUser.Id is not { } callerId
            || ticket.ExpectedLinkUserId is not { } expectedLinkUserId
            || callerId != expectedLinkUserId
        )
        {
            return Result.Failure<ExternalAuthHandoffResultDto>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (_userRepository is not null)
        {
            var operationalUser =
                await _userRepository.GetWithRolesAsync(callerId, ct)
                ?? await _userRepository.GetByIdIgnoreFiltersAsync(callerId, ct);
            if (operationalUser is null)
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );

            var userError = ValidateUserState(operationalUser);
            if (userError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(userError);

            var tenantError = await ValidateTenantHealthAsync(
                operationalUser.Tenant,
                operationalUser.TenantId ?? ticket.TargetTenantId,
                ct
            );
            if (tenantError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(tenantError);
        }

        if (ticket.PendingExternalLink is { } pendingLink)
        {
            if (pendingLink.UserId != callerId)
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );

            if (_externalLoginRepository is null || _unitOfWork is null)
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Validation("SSO_LINK_UNAVAILABLE", _l["sso.linkTargetUnavailable"])
                );

            var linkError = await CommitDeferredExternalLinkAsync(pendingLink, ct);
            if (linkError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(linkError);
        }

        return new ExternalAuthHandoffResultDto(
            Purpose: ExternalAuthPurposes.Link,
            Protocol: ticket.Protocol,
            ReturnOrigin: ticket.ReturnOrigin,
            ReturnPath: ReturnPathSanitizer.Sanitize(ticket.ReturnPath, "/account/security"),
            TargetTenantId: ticket.TargetTenantId.HasValue
                ? _idEncryption.Encrypt(ticket.TargetTenantId.Value)
                : null,
            TargetTenantCode: ticket.TargetTenantCode,
            Type: ticket.PrincipalType,
            Linked: ticket.Linked,
            ProviderName: ticket.ProviderName,
            Email: ticket.Email,
            ProviderKey: ticket.ProviderKey,
            IdentityProviderId: ticket.IdentityProviderId
        );
    }

    private async Task<Error?> CommitDeferredExternalLinkAsync(
        ExternalAuthPendingLinkData pendingLink,
        CancellationToken ct
    )
    {
        var bySubject = await _externalLoginRepository!.ListByIdentityProviderAndKeyAsync(
            pendingLink.IdentityProviderId,
            pendingLink.ProviderKey,
            ct
        );
        if (bySubject.Any(l => l.UserId != pendingLink.UserId))
            return Error.Conflict(
                "SSO_IDENTITY_LINKED_ELSEWHERE",
                _l["sso.identityLinkedElsewhere"]
            );

        var legacySubject = await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
            pendingLink.ProviderName,
            pendingLink.ProviderKey,
            ct
        );
        if (legacySubject.Any(l => l.UserId != pendingLink.UserId))
            return Error.Conflict(
                "SSO_IDENTITY_LINKED_ELSEWHERE",
                _l["sso.identityLinkedElsewhere"]
            );

        var existingForUser = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
            pendingLink.UserId,
            pendingLink.IdentityProviderId,
            pendingLink.ProviderName,
            ct
        );
        if (existingForUser is not null)
        {
            return string.Equals(
                existingForUser.ProviderKey,
                pendingLink.ProviderKey,
                StringComparison.Ordinal
            )
                ? null
                : Error.Conflict("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"]);
        }

        await _externalLoginRepository.AddAsync(
            new ExternalLogin
            {
                Id = Guid.NewGuid(),
                UserId = pendingLink.UserId,
                ProviderName = pendingLink.ProviderName,
                IdentityProviderId = pendingLink.IdentityProviderId,
                ProviderKey = pendingLink.ProviderKey,
                Email = pendingLink.Email,
                DisplayName = pendingLink.DisplayName,
                LinkedAt = DateTime.UtcNow,
            },
            ct
        );
        await _unitOfWork!.SaveChangesAsync(ct);
        return null;
    }

    private async Task<Error?> ValidateLivePrincipalEligibilityAsync(
        ExternalAuthHandoffTicket ticket,
        CancellationToken ct
    )
    {
        if (!AccountPrincipalTypes.IsValidFamily(ticket.PrincipalType))
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);

        var principalId = ticket.PrincipalId ?? TryExtractSubjectGuid(ticket.AccessToken);
        if (!principalId.HasValue || principalId.Value == Guid.Empty)
        {
            return ticket.TargetTenantId.HasValue
                ? await ValidateTenantHealthAsync(null, ticket.TargetTenantId, ct)
                : null;
        }

        if (
            _accountRevocationCache is not null
            && await _accountRevocationCache.IsTokenRevokedAsync(
                principalId.Value,
                ticket.CreatedAtUtc,
                ct
            )
        )
        {
            return Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"]);
        }

        var isCustomerAccount = ticket.PrincipalType == AccountPrincipalTypes.CustomerAccount;
        if (!isCustomerAccount && _userRepository is not null)
        {
            var operationalUser =
                await _userRepository.GetWithRolesAsync(principalId.Value, ct)
                ?? await _userRepository.GetByIdIgnoreFiltersAsync(principalId.Value, ct);
            if (operationalUser is null)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            var userError = ValidateUserState(operationalUser);
            if (userError is not null)
                return userError;

            return await ValidateTenantHealthAsync(
                operationalUser.Tenant,
                operationalUser.TenantId ?? ticket.TargetTenantId,
                ct
            );
        }
        if (isCustomerAccount && _customerAccountRepository is not null)
        {
            var customerAccount =
                await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
                    principalId.Value,
                    ct
                )
                ?? await _customerAccountRepository.GetByIdIgnoreFiltersAsync(principalId.Value, ct)
                ?? await _customerAccountRepository.GetByIdAsync(principalId.Value, ct);
            if (customerAccount is null)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            if (!customerAccount.IsActive || customerAccount.IsDeleted || !customerAccount.IsAccountActivated)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );
            if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, customerAccount.LockoutEnd)
                );
            }

            return await ValidateTenantHealthAsync(customerAccount.Tenant, customerAccount.TenantId, ct);
        }

        return ticket.TargetTenantId.HasValue
            ? await ValidateTenantHealthAsync(null, ticket.TargetTenantId, ct)
            : null;
    }

    private Error? ValidateUserState(DomainUser operationalUser)
    {
        if (!operationalUser.IsActive || operationalUser.IsDeleted || !operationalUser.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (operationalUser.LockoutEnd.HasValue && operationalUser.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, operationalUser.LockoutEnd)
            );
        }

        return null;
    }

    private async Task<Error?> ValidateTenantHealthAsync(
        TenantEntity? loadedTenant,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var tenant = loadedTenant;
        if (
            tenant is null
            && tenantId.HasValue
            && tenantId.Value != Guid.Empty
            && _tenantRepository is not null
        )
            tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ct);

        if (tenant is null)
            return null;

        if (tenant.IsSuspended)
        {
            var locKey =
                tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (!tenant.IsActive || tenant.IsDeleted)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);

        return null;
    }
}
