using Identity.Application.Services;
using AdminEntity = Identity.Domain.Entities.Admin;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Domain-verified auto-link trust checks for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private async Task<bool> IsTrustedForUnlinkedGlobalAutoLinkAsync(
        IdentityProviderEntity provider,
        AdminEntity candidate,
        string email,
        CancellationToken ct
    )
    {
        if (candidate.TenantId is null)
            return true;

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                providerTenantId: provider.TenantId,
                candidate.TenantId,
                candidate.Tenant,
                _tenantRepository,
                ct,
                provider.Slug,
                _idpRepository
            )
        )
        {
            return false;
        }

        return await ExternalProviderTenantPolicy.IsEmailDomainVerifiedForTenantAsync(
            _tenantDomainRepository,
            candidate.TenantId,
            email,
            ct
        );
    }
}
