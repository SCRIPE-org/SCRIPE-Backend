using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Single source of truth for "which enterprise SSO providers may this operator link".
/// Reuses <see cref="IIdentityProviderRepository.GetEnabledForOperationalUsersAsync"/> — the exact same
/// inherit/custom + slug-shadowing engine the anonymous <c>/login</c> page uses — so the Account
/// Console can never disagree with the login page.
/// </summary>
internal static class AccountSsoProviderResolver
{
    private static readonly TimeSpan IconSessionExpiration = TimeSpan.FromHours(1);

    /// <summary>
    /// Resolves the active, user-enabled providers for the principal's scope and annotates the
    /// ones the operator has already linked.
    /// </summary>
    public static async Task<IReadOnlyList<AvailableSsoProviderDto>> ResolveAsync(
        Guid userId,
        Guid? tenantId,
        IIdentityProviderRepository idpRepository,
        ITenantRepository tenantRepository,
        IExternalLoginRepository externalLoginRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILogger logger,
        CancellationToken ct
    )
    {
        var normalizedTenantId = tenantId is Guid tid && tid != Guid.Empty ? tid : (Guid?)null;

        var mode = "inherit";
        if (normalizedTenantId.HasValue)
        {
            var tenant = await tenantRepository.GetByIdWithSettingsAsync(
                normalizedTenantId.Value,
                ct
            );
            mode = tenant?.Settings?.IdentityProviderMode ?? "inherit";
        }

        var providers = await idpRepository.GetEnabledForOperationalUsersAsync(normalizedTenantId, mode, ct);
        if (providers.Count == 0)
            return [];

        var links = await externalLoginRepository.GetByUserIdAsync(userId, ct);

        var result = new List<AvailableSsoProviderDto>(providers.Count);
        foreach (var p in providers)
        {
            var link = links.FirstOrDefault(l =>
                l.IdentityProviderId == p.Id
                || (
                    l.IdentityProviderId is null
                    && string.Equals(l.ProviderName, p.Slug, StringComparison.OrdinalIgnoreCase)
                )
            );

            result.Add(
                new AvailableSsoProviderDto(
                    EncryptedId: idEncryption.Encrypt(p.Id),
                    Name: p.Name,
                    Slug: p.Slug,
                    Protocol: p.Protocol,
                    Scope: p.TenantId.HasValue ? "Organization" : "Global",
                    IconUrl: await DownloadSessionUrlResolver.ToSessionUrlAsync(
                        downloadService,
                        p.IconUrl,
                        IconSessionExpiration,
                        logger,
                        ct
                    ),
                    ButtonColor: p.ButtonColor,
                    ButtonLabel: p.ButtonLabel,
                    DisplayOrder: p.DisplayOrder,
                    IsLinked: link is not null,
                    LinkedEmail: link?.Email,
                    LinkedAtUtc: link is null ? null : link.LinkedAt,
                    ExternalLoginId: link?.Id
                )
            );
        }

        return result;
    }
}
