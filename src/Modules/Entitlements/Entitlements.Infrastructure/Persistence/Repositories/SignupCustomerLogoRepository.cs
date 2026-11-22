using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Signup Customer Logo Repository component within the identity, billing, or system layers.
/// </summary>
public class SignupCustomerLogoRepository
    : Repository<SignupCustomerLogo, Guid>,
        ISignupCustomerLogoRepository
{
    public SignupCustomerLogoRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<SignupCustomerLogo?> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        return await AsQueryable().FirstOrDefaultAsync(l => l.Key == key, ct);
    }

    public async Task<IReadOnlyList<SignupCustomerLogo>> GetActiveAsync(
        bool realDataOnly,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(l => l.IsActive);

        if (realDataOnly)
            query = query.Where(l => l.IsRealData);

        return await query.OrderBy(l => l.SortOrder).ToListAsync(ct);
    }
}
