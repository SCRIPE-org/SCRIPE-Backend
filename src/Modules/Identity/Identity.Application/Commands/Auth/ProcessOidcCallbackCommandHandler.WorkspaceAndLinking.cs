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

            if (row.UserId is { } userId)
            {
                var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
                if (operationalUser is not null && operationalUser.TenantId == userInfo.TenantId)
                    scoped.Add(row);
            }
            else if (row.CustomerAccountId is { } linkedCustomerAccountId)
            {
                var customerAccount = await _customerAccountRepository.GetByIdAsync(
                    linkedCustomerAccountId,
                    ct
                );
                if (customerAccount is not null && customerAccount.TenantId == userInfo.TenantId.Value)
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

        var userIds = rows.Where(r => r.UserId.HasValue)
            .Select(r => r.UserId!.Value)
            .Distinct()
            .ToList();
        var customerAccountRow = rows.FirstOrDefault(r => r.CustomerAccountId.HasValue);

        if (userIds.Count > 0)
        {
            if (!userInfo.EnabledForOperationalUsers)
            {
                if (
                    customerAccountRow?.CustomerAccountId is { } fallbackCustomerAccountId
                    && userInfo.EnabledForCustomerAccounts
                )
                {
                    return await IssueCustomerAccountTokensAsync(
                        fallbackCustomerAccountId,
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

            var users = await _userRepository.GetByIdsWithTenantAsync(userIds, ct);
            var active = await ExternalProviderTenantPolicy.FilterAllowedUsersAsync(
                users,
                userInfo.TenantId,
                userInfo.TargetTenantId,
                _tenantRepository,
                ct,
                userInfo.ProviderName,
                _idpRepository
            );
            if (active.Count == 0)
            {
                var scopeMismatch = users.Any(a =>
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

            return await CompleteUserLoginAsync(
                active[0].Id,
                userInfo,
                request.StaySignedIn,
                request.IpAddress,
                ct,
                active[0]
            );
        }

        if (customerAccountRow?.CustomerAccountId is { } customerAccountId)
        {
            if (!userInfo.EnabledForCustomerAccounts)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            return await IssueCustomerAccountTokensAsync(
                customerAccountId,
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

    private async Task<List<Identity.Domain.Entities.User>> ResolveActiveUsersAsync(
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

            var scopedUser = await _userRepository.GetByEmailAsync(email, userInfo.TenantId, ct);
            return scopedUser is null
                ? []
                : await ExternalProviderTenantPolicy.FilterAllowedUsersAsync(
                    [scopedUser],
                    userInfo.TenantId,
                    userInfo.TargetTenantId,
                    _tenantRepository,
                    ct,
                    userInfo.ProviderName,
                    _idpRepository
                );
        }

        var allMatchingUsers = await _userRepository.FindByEmailAcrossTenantsAsync(email, ct);
        var policyAllowed = await ExternalProviderTenantPolicy.FilterAllowedUsersAsync(
            allMatchingUsers,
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

        var verified = new List<Identity.Domain.Entities.User>();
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
