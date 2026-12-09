using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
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
    /// <summary>
    /// Initializes a new instance of <see cref="OperationalScopeGrantRepository"/>.
    /// </summary>
    public OperationalScopeGrantRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OperationalScopeGrant>> GetActiveForAdminAndTenantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return await AsNoTracking()
            .Where(g =>
                g.AdminId == adminId
                && g.TenantId == tenantId
                && !g.IsDeleted
                && !g.IsRevoked
                && g.GrantedAt <= now
                && (g.ExpiresAt == null || g.ExpiresAt > now)
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> HasActiveTenantContextGrantAsync(
        Guid adminId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.IdentityResolution,
            "OperationalScopeGrantRepository.HasActiveTenantContextGrantAsync"
        );
        var now = DateTime.UtcNow;
        return await DbSet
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
                    && g.Tenant.IsActive
                    && !g.Tenant.IsSuspended,
                ct
            );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetActiveTenantContextTargetIdsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.IdentityResolution,
            "OperationalScopeGrantRepository.GetActiveTenantContextTargetIdsAsync"
        );
        var now = DateTime.UtcNow;
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(g =>
                g.AdminId == adminId
                && g.TargetKind == Identity.Domain.Enums.OperationalScopeTargetKind.TenantContext
                && g.TargetId == g.TenantId
                && !g.IsDeleted
                && !g.IsRevoked
                && g.GrantedAt <= now
                && g.ExpiresAt.HasValue
                && g.ExpiresAt.Value > now
                && !g.Tenant.IsDeleted
                && g.Tenant.IsActive
                && !g.Tenant.IsSuspended
            )
            .Select(g => g.TenantId)
            .Distinct()
            .ToListAsync(ct);
    }
}
