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
            .Include(e => e.Admin)
            .Include(e => e.CustomerAccount)
            .Where(new ExternalLoginByProviderSpec(providerName, providerKey))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(new ExternalLoginByAdminSpec(adminId))
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalLogin>> GetByCustomerAccountIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(new ExternalLoginByCustomerAccountSpec(userId))
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByAdminAndProviderAsync(
        Guid adminId,
        string providerName,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new ExternalLoginByAdminAndProviderSpec(adminId, providerName))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<ExternalLogin?> GetByCustomerAccountAndProviderAsync(
        Guid userId,
        string providerName,
        CancellationToken ct = default
    )
    {
        // No dedicated spec for user+provider combo (rare query) — inline is acceptable
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.CustomerAccountId == userId && e.ProviderName == providerName,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<int> CountByAdminIdAsync(Guid adminId, CancellationToken ct = default)
    {
        return await AsNoTracking().Where(new ExternalLoginByAdminSpec(adminId)).CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountByCustomerAccountIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new ExternalLoginByCustomerAccountSpec(userId))
            .CountAsync(ct);
    }

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"ExternalLoginRepository.{operation}"
        );
}
