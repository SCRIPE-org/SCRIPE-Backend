using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Identity provider link projections for <see cref="SovereignAccountRepository"/>.
/// </summary>
public sealed partial class SovereignAccountRepository
{
    /// <inheritdoc />
    public async Task<
        IReadOnlyList<UserIdentityProviderLinkReadModel>
    > GetIdentityProvidersWithLinksAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetIdentityProvidersWithLinksAsync));
        // Honour the tenant's identityProviderMode: "custom" hides inherited global providers.
        var customMode =
            tenantId.HasValue
            && string.Equals(
                await _db
                    .TenantSettings.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(s => s.TenantId == tenantId.Value)
                    .Select(s => s.IdentityProviderMode)
                    .FirstOrDefaultAsync(ct),
                "custom",
                StringComparison.OrdinalIgnoreCase
            );

        var candidates = await _db
            .IdentityProviders.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p =>
                !p.IsDeleted
                && p.IsActive
                && p.EnabledForOperationalUsers
                && (p.TenantId == tenantId || (!customMode && p.TenantId == null))
            )
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);

        // Tenant-owned providers shadow global providers that share the same slug.
        var providers = candidates
            .GroupBy(p => p.Slug, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.FirstOrDefault(p => p.TenantId.HasValue) ?? g.First())
            .OrderBy(p => p.DisplayOrder)
            .Take(20)
            .ToList();

        var links = await _db
            .ExternalLogins.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.UserId == userId && !l.IsDeleted)
            .ToListAsync(ct);

        return providers
            .Select(p =>
            {
                var link = links.FirstOrDefault(l =>
                    l.IdentityProviderId == p.Id
                    || string.Equals(l.ProviderName, p.Slug, StringComparison.OrdinalIgnoreCase)
                );
                return new UserIdentityProviderLinkReadModel(
                    p.Id,
                    p.Name,
                    p.Slug,
                    p.Protocol,
                    link is not null,
                    link?.ProviderKey,
                    link?.Email,
                    link?.LinkedAt ?? link?.CreatedAt
                );
            })
            .ToList();
    }
}
