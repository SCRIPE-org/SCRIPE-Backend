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
    )
    {
        using var _ = BeginPreAuth(nameof(ListByIdentityProviderAndKeyAsync));
        return await AsNoTracking()
            .Where(e => e.IdentityProviderId == identityProviderId && e.ProviderKey == providerKey)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> ListLegacyBySlugAndKeyAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(ListLegacyBySlugAndKeyAsync));
        return await AsNoTracking()
            .Where(e =>
                e.IdentityProviderId == null
                && e.ProviderName == providerName
                && e.ProviderKey == providerKey
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByUserAndIdentityProviderAsync(
        Guid userId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(GetByUserAndIdentityProviderAsync));
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                e =>
                    e.UserId == userId
                    && (
                        e.IdentityProviderId == identityProviderId
                        || (e.IdentityProviderId == null && e.ProviderName == providerName)
                    ),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByCustomerAccountAndIdentityProviderAsync(
        Guid customerAccountId,
        Guid identityProviderId,
        string providerName,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(GetByCustomerAccountAndIdentityProviderAsync));
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                e =>
                    e.CustomerAccountId == customerAccountId
                    && (
                        e.IdentityProviderId == identityProviderId
                        || (e.IdentityProviderId == null && e.ProviderName == providerName)
                    ),
                ct
            );
    }

    /// <inheritdoc />
    public async Task MarkUsedAsync(
        Guid externalLoginId,
        Guid identityProviderId,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(MarkUsedAsync));
        await AsQueryable()
            .Where(e => e.Id == externalLoginId)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(e => e.LastUsedAt, (DateTime?)utcNow)
                        .SetProperty(e => e.IdentityProviderId, (Guid?)identityProviderId),
                ct
            );
    }
}
