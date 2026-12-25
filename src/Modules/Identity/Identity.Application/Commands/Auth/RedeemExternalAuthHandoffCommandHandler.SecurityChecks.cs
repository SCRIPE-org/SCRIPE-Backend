using System.Text.Json;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using AdminEntity = Identity.Domain.Entities.User;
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
            || ticket.ExpectedLinkAdminId is not { } expectedLinkAdminId
            || callerId != expectedLinkAdminId
        )
        {
            return Result.Failure<ExternalAuthHandoffResultDto>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (_adminRepository is not null)
        {
            var admin =
                await _adminRepository.GetWithRolesAsync(callerId, ct)
                ?? await _adminRepository.GetByIdIgnoreFiltersAsync(callerId, ct);
            if (admin is null)
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );

            var adminError = ValidateAdminState(admin);
            if (adminError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(adminError);

            var tenantError = await ValidateTenantHealthAsync(
                admin.Tenant,
                admin.TenantId ?? ticket.TargetTenantId,
                ct
            );
            if (tenantError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(tenantError);
        }

        if (ticket.PendingExternalLink is { } pendingLink)
        {
            if (pendingLink.AdminId != callerId)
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
        if (bySubject.Any(l => l.UserId != pendingLink.AdminId))
            return Error.Conflict(
                "SSO_IDENTITY_LINKED_ELSEWHERE",
                _l["sso.identityLinkedElsewhere"]
            );

        var legacySubject = await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
            pendingLink.ProviderName,
            pendingLink.ProviderKey,
            ct
        );
        if (legacySubject.Any(l => l.UserId != pendingLink.AdminId))
            return Error.Conflict(
                "SSO_IDENTITY_LINKED_ELSEWHERE",
                _l["sso.identityLinkedElsewhere"]
            );

        var existingForAdmin = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
            pendingLink.AdminId,
            pendingLink.IdentityProviderId,
            pendingLink.ProviderName,
            ct
        );
        if (existingForAdmin is not null)
        {
            return string.Equals(
                existingForAdmin.ProviderKey,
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
                UserId = pendingLink.AdminId,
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
        if (!isCustomerAccount && _adminRepository is not null)
        {
            var admin =
                await _adminRepository.GetWithRolesAsync(principalId.Value, ct)
                ?? await _adminRepository.GetByIdIgnoreFiltersAsync(principalId.Value, ct);
            if (admin is null)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            var adminError = ValidateAdminState(admin);
            if (adminError is not null)
                return adminError;

            return await ValidateTenantHealthAsync(
                admin.Tenant,
                admin.TenantId ?? ticket.TargetTenantId,
                ct
            );
        }
        if (isCustomerAccount && _customerAccountRepository is not null)
        {
            var user =
                await _customerAccountRepository.GetByIdTrackedWithTenantAsync(
                    principalId.Value,
                    ct
                )
                ?? await _customerAccountRepository.GetByIdIgnoreFiltersAsync(principalId.Value, ct)
                ?? await _customerAccountRepository.GetByIdAsync(principalId.Value, ct);
            if (user is null)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );

            if (!user.IsActive || user.IsDeleted || !user.IsAccountActivated)
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"]
                );
            if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
                );
            }

            return await ValidateTenantHealthAsync(user.Tenant, user.TenantId, ct);
        }

        return ticket.TargetTenantId.HasValue
            ? await ValidateTenantHealthAsync(null, ticket.TargetTenantId, ct)
            : null;
    }

    private Error? ValidateAdminState(AdminEntity admin)
    {
        if (!admin.IsActive || admin.IsDeleted || !admin.IsAccountActivated)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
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
