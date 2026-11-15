using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private async Task<List<Identity.Domain.Entities.Admin>> ResolveActiveAdminsAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
        {
            return [];
        }

        if (userInfo.TenantId.HasValue)
        {
            var scopedAdmin = await _adminRepository.GetByEmailAsync(
                email,
                userInfo.TenantId,
                ct
            );
            return scopedAdmin is { IsActive: true, IsAccountActivated: true }
                ? [scopedAdmin]
                : [];
        }

        var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(
            email,
            ct
        );
        return allMatchingAdmins
            .Where(a => a.IsActive && a.IsAccountActivated)
            .ToList();
    }

    private async Task EnsureAdminExternalLoginsAsync(
        List<Identity.Domain.Entities.Admin> activeAdmins,
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        foreach (var matchedAdmin in activeAdmins)
        {
            var existsAlready = await _externalLoginRepository.GetByAdminAndProviderAsync(
                matchedAdmin.Id,
                userInfo.ProviderName,
                ct
            );
            if (existsAlready is null)
            {
                await _externalLoginRepository.AddAsync(
                    new ExternalLogin
                    {
                        AdminId = matchedAdmin.Id,
                        ProviderName = userInfo.ProviderName,
                        ProviderKey = userInfo.Subject,
                        Email = userInfo.Email,
                        DisplayName = userInfo.Name,
                        LinkedAt = DateTime.UtcNow,
                    },
                    ct
                );
            }
        }
        await _unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<OidcAuthResult> CreateWorkspaceSelectionResultAsync(
        List<Identity.Domain.Entities.Admin> activeAdmins,
        OidcUserInfo userInfo,
        string encryptedProviderId,
        CancellationToken ct
    )
    {
        var tempToken = Guid.NewGuid().ToString("N");
        var cacheKey = $"sso-login-selection:{tempToken}";

        await _cache.SetAsync(
            cacheKey,
            new SsoTempLoginData
            {
                Email = userInfo.Email ?? string.Empty,
                ProviderName = userInfo.ProviderName,
                ProviderKey = userInfo.Subject,
                ProviderId = encryptedProviderId,
            },
            TimeSpan.FromMinutes(15),
            ct
        );

        var workspaces = activeAdmins
            .Select(a => new OidcWorkspaceDto(
                TenantId: a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : "",
                TenantCode: a.Tenant?.Code ?? "",
                TenantName: a.Tenant?.Name
                    ?? (
                        a.TenantId == null
                            ? _l["auth.platformAdministration"]
                            : "Unknown"
                    ),
                LogoUrl: a.Tenant?.Settings?.LogoUrl,
                IsPlatformAdmin: a.TenantId == null,
                IsActivated: a.IsAccountActivated,
                IsDisabled: false,
                IsPasswordVerified: true
            ))
            .ToList();

        return new OidcAuthResult(
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces,
            Token: tempToken,
            ProviderName: userInfo.ProviderName,
            Email: userInfo.Email,
            ProviderKey: userInfo.Subject,
            IdentityProviderId: encryptedProviderId
        );
    }

    private async Task<ExternalLogin?> FindOrAutoLinkUserAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
        {
            return null;
        }

        // Auto-link: check if a User exists with this email, scoped to the provider's
        // own tenant for tenant-registered custom providers.
        var existingUser = await _userRepository.GetByEmailAsync(
            email,
            userInfo.TenantId,
            ct
        );
        if (existingUser == null)
        {
            return null;
        }

        var externalLogin = await _externalLoginRepository.GetByUserAndProviderAsync(
            existingUser.Id,
            userInfo.ProviderName,
            ct
        );
        if (externalLogin == null)
        {
            externalLogin = new ExternalLogin
            {
                UserId = existingUser.Id,
                ProviderName = userInfo.ProviderName,
                ProviderKey = userInfo.Subject,
                Email = userInfo.Email,
                DisplayName = userInfo.Name,
                LinkedAt = DateTime.UtcNow,
            };
            await _externalLoginRepository.AddAsync(externalLogin, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return externalLogin;
    }
}
