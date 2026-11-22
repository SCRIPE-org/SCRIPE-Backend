using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Signup Welcome Content Repository component within the identity, billing, or system layers.
/// </summary>
public class SignupWelcomeContentRepository
    : Repository<SignupWelcomeContent, Guid>,
        ISignupWelcomeContentRepository
{
    public SignupWelcomeContentRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<SignupWelcomeContent?> GetByKeyAsync(
        string key,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().FirstOrDefaultAsync(c => c.Key == key, ct);
    }

    public async Task<SignupWelcomeContent?> GetActiveAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Key)
            .FirstOrDefaultAsync(ct);
    }
}
