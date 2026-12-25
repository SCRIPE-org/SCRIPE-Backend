using System.Security.Cryptography;
using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using AdminEntity = Identity.Domain.Entities.User;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Multi-workspace selection ticket creation for <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private const int WorkspaceTicketMinutes = 15;

    private async Task<Result<SamlAuthResult>> CreateSamlWorkspaceSelectionResultAsync(
        List<AdminEntity> admins,
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string email,
        bool allowVerifiedDomainAutoLink,
        CancellationToken ct
    )
    {
        if (_cache is null || _idEncryption is null)
            return NoLinkedAccount();

        var tempToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var tokenHash = ExternalAuthTokenHash.Hash(tempToken);
        var encryptedProviderId = _idEncryption.Encrypt(provider.Id);

        await _cache.SetAsync(
            $"auth:ext-ws-select:{tokenHash}",
            new SsoTempLoginData
            {
                Email = email,
                ProviderName = provider.Name,
                ProviderKey = request.Subject,
                ProviderId = encryptedProviderId,
                IdentityProviderId = provider.Id,
                AdminIds = admins.Select(a => a.Id).ToList(),
                TrustIdpMfa = provider.TrustIdpMfa,
                MfaSatisfied = request.MfaSatisfied,
                StaySignedIn = request.StaySignedIn,
                ReturnOrigin = request.ReturnOrigin,
                ReturnPath = request.ReturnPath,
                Protocol = "saml",
                TargetTenantCode = request.TargetTenantCode,
                AllowVerifiedDomainAutoLink = allowVerifiedDomainAutoLink,
                BrowserBindingHash = request.BrowserBindingHash,
            },
            TimeSpan.FromMinutes(WorkspaceTicketMinutes),
            ct
        );

        var workspaces = admins
            .Select(a => new OidcWorkspaceDto(
                TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                TenantCode: a.Tenant?.Code ?? "",
                TenantName: a.Tenant?.Name
                    ?? (a.TenantId == null ? _l["auth.platformAdministration"] : "Unknown"),
                LogoUrl: a.Tenant?.Settings?.LogoUrl,
                IsPlatformAdmin: a.TenantId == null,
                IsActivated: a.IsAccountActivated,
                IsDisabled: false,
                IsPasswordVerified: true
            ))
            .ToList();

        return new SamlAuthResult(
            AccessToken: string.Empty,
            RefreshToken: string.Empty,
            Type: AccountPrincipalTypes.User,
            SubscriptionStatus: null,
            GracePhase: null,
            EditionName: null,
            StaySignedIn: request.StaySignedIn,
            RequiresWorkspaceSelection: true,
            WorkspaceSelectionToken: tempToken,
            AvailableWorkspaces: workspaces,
            Email: email,
            ProviderName: provider.Name,
            ProviderKey: request.Subject,
            IdentityProviderId: encryptedProviderId,
            ReturnOrigin: request.ReturnOrigin,
            ReturnPath: request.ReturnPath,
            TargetTenantId: request.TargetTenantId,
            TargetTenantCode: request.TargetTenantCode,
            BrowserBindingHash: request.BrowserBindingHash
        );
    }

    private Task<List<AdminEntity>> FilterAllowedWorkspaceAdminsAsync(
        IEnumerable<AdminEntity> admins,
        Guid? providerTenantId,
        string? providerSlug,
        Guid? targetTenantId,
        CancellationToken ct
    ) =>
        ExternalProviderTenantPolicy.FilterAllowedAdminsAsync(
            admins,
            providerTenantId,
            targetTenantId,
            _tenantRepository,
            ct,
            providerSlug,
            _idpRepository
        );
}
