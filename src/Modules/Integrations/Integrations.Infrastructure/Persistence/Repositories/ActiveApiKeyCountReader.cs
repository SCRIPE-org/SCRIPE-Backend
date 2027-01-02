using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence.Repositories;

/// <summary>Matches the API key lifecycle at dispatch, including keys without an expiry.</summary>
public sealed class ActiveApiKeyCountReader(IntegrationsDbContext db) : IActiveApiKeyCountReader
{
    public Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct) =>
        db.ApiKeys.AsNoTracking()
            .CountAsync(
                key => key.TenantId == tenantId
                    && !key.IsDeleted
                    && key.RevokedAt == null
                    && (key.ExpiresAt == null || key.ExpiresAt > nowUtc),
                ct
            );
}
