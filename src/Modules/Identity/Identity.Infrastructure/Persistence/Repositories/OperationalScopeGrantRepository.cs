using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the OperationalScopeGrantRepository type.
/// </summary>
public sealed class OperationalScopeGrantRepository
    : Repository<OperationalScopeGrant, Guid>,
        IOperationalScopeGrantRepository
{
    public OperationalScopeGrantRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<OperationalScopeGrant>> GetActiveForAdminAndTenantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(g =>
                g.AdminId == adminId
                && g.TenantId == tenantId
                && !g.IsRevoked
                && (g.ExpiresAt == null || g.ExpiresAt > DateTime.UtcNow)
            )
            .ToListAsync(ct);

    public Task<bool> HasActiveTenantContextGrantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                g =>
                    g.AdminId == adminId
                    && g.TenantId == tenantId
                    && g.TargetKind
                        == Identity.Domain.Enums.OperationalScopeTargetKind.TenantContext
                    && g.TargetId == tenantId
                    && !g.IsDeleted
                    && !g.IsRevoked
                    && g.GrantedAt <= now
                    && g.ExpiresAt.HasValue
                    && g.ExpiresAt.Value > now
                    && !g.Tenant.IsDeleted
                    && !g.Tenant.IsSuspended,
                ct
            );
    }
}
