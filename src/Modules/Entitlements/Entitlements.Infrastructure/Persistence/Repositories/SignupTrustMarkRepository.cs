using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for signup welcome-screen trust marks.
/// </summary>
public class SignupTrustMarkRepository
    : Repository<SignupTrustMark, Guid>, ISignupTrustMarkRepository
{
    public SignupTrustMarkRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<SignupTrustMark?> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        return await AsQueryable().FirstOrDefaultAsync(m => m.Key == key, ct);
    }

    public async Task<IReadOnlyList<SignupTrustMark>> GetActiveAsync(
        bool realDataOnly,
        CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(m => m.IsActive);

        if (realDataOnly)
            query = query.Where(m => m.IsRealData);

        return await query.OrderBy(m => m.SortOrder).ToListAsync(ct);
    }
}
