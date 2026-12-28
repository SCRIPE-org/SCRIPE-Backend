using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Services;

/// <summary>
/// Auto-linking user resolution and SSO initiation target validation for
/// <see cref="ExternalProviderTenantPolicy"/>.
/// </summary>
public static partial class ExternalProviderTenantPolicy
{
    /// <summary>
    /// Resolves an end user for verified-email auto-linking within explicit tenant scope or safely
    /// across <c>"inherit"</c>-mode tenants when the identity provider is global.
    /// </summary>
    public static async Task<(
        CustomerAccountEntity? CustomerAccount,
        Error? Failure
    )> ResolveCustomerAccountForAutoLinkAsync(
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository? tenantRepository,
        string email,
        Guid? providerTenantId,
        Guid? targetTenantId,
        string forbiddenMessage,
        CancellationToken ct,
        string? providerSlug = null,
        IIdentityProviderRepository? idpRepository = null
    )
    {
        if (
            providerTenantId.HasValue
            && targetTenantId.HasValue
            && providerTenantId.Value != targetTenantId.Value
        )
            return (null, null);

        var scopedTenantId = providerTenantId ?? targetTenantId;
        CustomerAccountEntity? candidate;
        if (scopedTenantId.HasValue)
        {
            candidate = await customerAccountRepository.GetByEmailAsync(email, scopedTenantId, ct);
        }
        else
        {
            var crossTenant = await customerAccountRepository.FindByEmailAcrossTenantsAsync(
                email,
                ct
            );
            var allowed = new List<CustomerAccountEntity>();
            foreach (var customerAccount in crossTenant)
            {
                if (
                    customerAccount.IsDeleted
                    || !IsTenantHealthy(customerAccount.Tenant)
                    || !await IsProviderAllowedForPrincipalAsync(
                        providerTenantId: null,
                        customerAccount.TenantId,
                        customerAccount.Tenant,
                        tenantRepository,
                        ct,
                        providerSlug,
                        idpRepository
                    )
                )
                {
                    continue;
                }

                allowed.Add(customerAccount);
            }

            if (allowed.Count > 1)
                return (null, Error.Forbidden(ErrorCodes.Forbidden, forbiddenMessage));

            if (allowed.Count == 1)
                candidate = allowed[0];
            else if (crossTenant.Count > 0)
                return (null, Error.Forbidden(ErrorCodes.Forbidden, forbiddenMessage));
            else
                candidate = await customerAccountRepository.GetByEmailAsync(email, null, ct);
        }

        if (candidate is null)
            return (null, null);

        if (
            !await IsProviderAllowedForPrincipalAsync(
                providerTenantId,
                candidate.TenantId,
                candidate.Tenant,
                tenantRepository,
                ct,
                providerSlug,
                idpRepository
            )
        )
        {
            return (null, Error.Forbidden(ErrorCodes.Forbidden, forbiddenMessage));
        }

        return (candidate, null);
    }

    /// <summary>
    /// Validates optional <paramref name="requestedTenantId"/> and <paramref name="requestedTenantCode"/>
    /// hints at SSO challenge/login initiation against <paramref name="provider"/> scope, slug
    /// shadowing, and the target tenant's <c>IdentityProviderMode</c> policy.
    /// </summary>
    public static async Task<(Error? Error, Guid? ResolvedTenantId)> ValidateInitiationTargetAsync(
        IdentityProviderEntity provider,
        Guid? requestedTenantId,
        string? requestedTenantCode,
        ITenantRepository? tenantRepository,
        CancellationToken ct,
        IIdentityProviderRepository? idpRepository = null
    )
    {
        if (
            requestedTenantId.HasValue
            && provider.TenantId.HasValue
            && provider.TenantId.Value != requestedTenantId.Value
        )
        {
            return (
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "This identity provider belongs to another organization."
                ),
                requestedTenantId
            );
        }

        if (tenantRepository is null)
            return (null, requestedTenantId);

        TenantEntity? targetTenant = null;
        if (requestedTenantId.HasValue)
        {
            targetTenant = await tenantRepository.GetByIdWithSettingsAsync(
                requestedTenantId.Value,
                ct
            );
            if (targetTenant is null || !IsTenantHealthy(targetTenant))
            {
                return (
                    Error.Forbidden(
                        ErrorCodes.AccountDeactivated,
                        "Target workspace is inactive or unavailable."
                    ),
                    requestedTenantId
                );
            }
        }
        else if (!string.IsNullOrWhiteSpace(requestedTenantCode))
        {
            var byCode = await tenantRepository.GetByCodeAsync(requestedTenantCode.Trim(), ct);
            if (byCode is null)
                return (
                    Error.NotFound(ErrorCodes.NotFound, "Target workspace was not found."),
                    null
                );

            targetTenant = await tenantRepository.GetByIdWithSettingsAsync(byCode.Id, ct) ?? byCode;
        }

        if (targetTenant is null)
            return (null, requestedTenantId);

        if (!IsTenantHealthy(targetTenant))
        {
            return (
                Error.Forbidden(
                    ErrorCodes.AccountDeactivated,
                    "Target workspace is inactive or unavailable."
                ),
                targetTenant.Id
            );
        }

        if (
            !await IsProviderAllowedForPrincipalAsync(
                provider.TenantId,
                targetTenant.Id,
                targetTenant,
                tenantRepository,
                ct,
                provider.Slug,
                idpRepository
            )
        )
        {
            return (
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "This identity provider is not enabled for the target workspace."
                ),
                targetTenant.Id
            );
        }

        return (null, targetTenant.Id);
    }
}
