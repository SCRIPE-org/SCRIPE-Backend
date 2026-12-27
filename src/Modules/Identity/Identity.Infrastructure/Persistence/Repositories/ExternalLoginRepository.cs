using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the External Login Repository component within the identity, billing, or system layers.
/// </summary>
public partial class ExternalLoginRepository
    : Repository<ExternalLogin, Guid>,
        IExternalLoginRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginRepository"/>.
    /// </summary>
    public ExternalLoginRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByProviderAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(GetByProviderAsync));
        return await AsNoTracking()
            .Include(e => e.User)
            .Include(e => e.CustomerAccount)
            .Where(new ExternalLoginByProviderSpec(providerName, providerKey))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(new ExternalLoginByUserSpec(userId))
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> GetByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(new ExternalLoginByCustomerAccountSpec(customerAccountId))
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByUserAndProviderAsync(
        Guid userId,
        string providerName,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new ExternalLoginByUserAndProviderSpec(userId, providerName))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByCustomerAccountAndProviderAsync(
        Guid customerAccountId,
        string providerName,
        CancellationToken ct = default
    )
    {
        // No dedicated spec for user+provider combo (rare query) — inline is acceptable
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.CustomerAccountId == customerAccountId && e.ProviderName == providerName,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<int> CountByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        return await AsNoTracking().Where(new ExternalLoginByUserSpec(userId)).CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new ExternalLoginByCustomerAccountSpec(customerAccountId))
            .CountAsync(ct);
    }

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"ExternalLoginRepository.{operation}"
        );
}
