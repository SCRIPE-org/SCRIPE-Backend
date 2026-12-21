using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Subject-based account lookup, subject-swap protection, and verified-email auto-linking for
/// <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private readonly record struct LinkAttempt(ExternalLogin? Login, Error? Failure);

    private async Task<List<ExternalLogin>> FindLinkedLoginsAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var rows = (
            await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
                userInfo.IdentityProviderId,
                userInfo.Subject,
                ct
            )
        ).ToList();
        if (rows.Count > 0)
            return rows;

        // Legacy rows were stored without IdentityProviderId. A slug is only unique per tenant, so a legacy match
        // must additionally belong to the tenant scope of the provider that just authenticated the user.
        var legacy = await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
            userInfo.ProviderName,
            userInfo.Subject,
            ct
        );
        var scoped = new List<ExternalLogin>();
        foreach (var row in legacy)
        {
            if (userInfo.TenantId is null)
            {
                scoped.Add(row);
                continue;
            }

            if (row.AdminId is { } adminId)
            {
                var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
                if (admin is not null && admin.TenantId == userInfo.TenantId)
                    scoped.Add(row);
            }
            else if (row.CustomerAccountId is { } userId)
            {
                var user = await _customerAccountRepository.GetByIdAsync(userId, ct);
                if (user is not null && user.TenantId == userInfo.TenantId.Value)
                    scoped.Add(row);
            }
        }

        return scoped;
    }

    private async Task<Result<OidcAuthResult>> SignInExistingLoginsAsync(
        List<ExternalLogin> rows,
        OidcUserInfo userInfo,
        ProcessOidcCallbackCommand request,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        foreach (var row in rows)
            await _externalLoginRepository.MarkUsedAsync(
                row.Id,
                userInfo.IdentityProviderId,
                now,
                ct
            );

        var adminIds = rows.Where(r => r.AdminId.HasValue)
            .Select(r => r.AdminId!.Value)
            .Distinct()
            .ToList();
        var userRow = rows.FirstOrDefault(r => r.CustomerAccountId.HasValue);

        if (adminIds.Count > 0)
        {
            if (!userInfo.EnabledForAdmins)
            {
                if (
                    userRow?.CustomerAccountId is { } fallbackUserId
                    && userInfo.EnabledForCustomerAccounts
                )
                {
                    return await IssueCustomerAccountTokensAsync(
                        fallbackUserId,
                        userInfo,
                        request.StaySignedIn,
                        request.IpAddress,
                        ct
                    );
                }

                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var admins = await _adminRepository.GetByIdsWithTenantAsync(adminIds, ct);
            var active = await ExternalProviderTenantPolicy.FilterAllowedAdminsAsync(
                admins,
                userInfo.TenantId,
                userInfo.TargetTenantId,
                _tenantRepository,
                ct,
                userInfo.ProviderName,
                _idpRepository
            );
            if (active.Count == 0)
            {
                var scopeMismatch = admins.Any(a =>
                    a.IsActive
                    && a.IsAccountActivated
                    && !a.IsDeleted
                    && ExternalProviderTenantPolicy.IsTenantHealthy(a.Tenant)
                );
                return Result.Failure<OidcAuthResult>(
                    scopeMismatch
                        ? Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                        : Error.Validation(
                            ErrorCodes.ValidationFailed,
                            _l["auth.accountDeactivated"]
                        )
                );
            }

            if (active.Count > 1)
            {
                return await CreateWorkspaceSelectionResultAsync(
                    active,
                    userInfo,
                    request.ProviderId,
                    request.StaySignedIn,
                    ct
                );
            }

            return await CompleteAdminLoginAsync(
                active[0].Id,
                userInfo,
                request.StaySignedIn,
                request.IpAddress,
                ct,
                active[0]
            );
        }

        if (userRow?.CustomerAccountId is { } userId)
        {
            if (!userInfo.EnabledForCustomerAccounts)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            return await IssueCustomerAccountTokensAsync(
                userId,
                userInfo,
                request.StaySignedIn,
                request.IpAddress,
                ct
            );
        }

        return Result.Failure<OidcAuthResult>(
            Error.Validation(ErrorCodes.ValidationFailed, _l["sso.invalidExternalLogin"])
        );
    }

    private async Task<List<Identity.Domain.Entities.Admin>> ResolveActiveAdminsAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
            return [];

        // A tenant-registered provider may only ever resolve to accounts of its own tenant; only platform-managed
        // (system-wide) providers search across tenants (workspace picker).
        if (userInfo.TenantId.HasValue)
        {
            if (
                userInfo.TargetTenantId.HasValue
                && userInfo.TargetTenantId.Value != userInfo.TenantId.Value
            )
            {
                return [];
            }

            var scopedAdmin = await _adminRepository.GetByEmailAsync(email, userInfo.TenantId, ct);
            return scopedAdmin is null
                ? []
                : await ExternalProviderTenantPolicy.FilterAllowedAdminsAsync(
                    [scopedAdmin],
                    userInfo.TenantId,
                    userInfo.TargetTenantId,
                    _tenantRepository,
                    ct,
                    userInfo.ProviderName,
                    _idpRepository
                );
        }

        var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(email, ct);
        var policyAllowed = await ExternalProviderTenantPolicy.FilterAllowedAdminsAsync(
            allMatchingAdmins,
            providerTenantId: null,
            userInfo.TargetTenantId,
            _tenantRepository,
            ct,
            userInfo.ProviderName,
            _idpRepository
        );
        if (policyAllowed.Count == 0)
            return [];
        if (_tenantDomainRepository is null)
            return [];

        var verified = new List<Identity.Domain.Entities.Admin>();
        foreach (var candidate in policyAllowed)
        {
            if (
                await ExternalProviderTenantPolicy.IsEmailDomainVerifiedForTenantAsync(
                    _tenantDomainRepository,
                    candidate.TenantId,
                    email,
                    ct
                )
            )
            {
                verified.Add(candidate);
            }
        }

        return verified;
    }
}
