using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Identity-provider-scoped lookups for <see cref="ExternalLoginRepository"/>.
/// </summary>
public partial class ExternalLoginRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> ListByIdentityProviderAndKeyAsync(
        Guid identityProviderId,
        string providerKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.IdentityProviderId == identityProviderId && e.ProviderKey == providerKey)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> ListLegacyBySlugAndKeyAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.IdentityProviderId == null
                && e.ProviderName == providerName
                && e.ProviderKey == providerKey
            )
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByAdminAndIdentityProviderAsync(
        Guid adminId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                e =>
                    e.AdminId == adminId
                    && (
                        e.IdentityProviderId == identityProviderId
                        || (e.IdentityProviderId == null && e.ProviderName == providerName)
                    ),
                ct
            );

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByUserAndIdentityProviderAsync(
        Guid userId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                e =>
                    e.UserId == userId
                    && (
                        e.IdentityProviderId == identityProviderId
                        || (e.IdentityProviderId == null && e.ProviderName == providerName)
                    ),
                ct
            );

    /// <inheritdoc />
    public async Task MarkUsedAsync(
        Guid externalLoginId,
        Guid identityProviderId,
        DateTime utcNow,
        CancellationToken ct = default
    ) =>
        await AsQueryable()
            .Where(e => e.Id == externalLoginId)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(e => e.LastUsedAt, (DateTime?)utcNow)
                        .SetProperty(e => e.IdentityProviderId, (Guid?)identityProviderId),
                ct
            );
}
