using Core.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>Only credential counts leave Identity. Keep the normal tenant filters in force.</summary>
public sealed class ActivePersonalTokenCountReader(IdentityDbContext db)
    : IActivePersonalTokenCountReader
{
    public Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct) =>
        db.PersonalAccessTokens.AsNoTracking()
            .CountAsync(
                token => token.TenantId == tenantId
                    && !token.IsDeleted
                    && token.RevokedAtUtc == null
                    && token.ExpiresAtUtc > nowUtc,
                ct
            );
}
