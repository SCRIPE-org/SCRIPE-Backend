using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="TenantMembership"/> — cross-tenant access grants for users.
/// </summary>
public class TenantMembershipRepository
    : Repository<TenantMembership, Guid>,
        ITenantMembershipRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="TenantMembershipRepository"/>.
    /// </summary>
    public TenantMembershipRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantMembership>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantMembershipRepository.GetActiveForUserAsync"
        );
        var now = DateTime.UtcNow;
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                !m.IsDeleted
                && m.UserId == userId
                && (m.ExpiresAt == null || m.ExpiresAt > now)
                && !m.MemberTenant.IsDeleted
                && m.MemberTenant.IsActive
                && !m.MemberTenant.IsSuspended
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<TenantMembership?> GetByUserAndTenantAsync(
        Guid userId,
        Guid memberTenantId,
        CancellationToken ct = default
    ) =>
        await AsQueryable()
            .FirstOrDefaultAsync(
                m => m.UserId == userId && m.MemberTenantId == memberTenantId,
                ct
            );

    /// <inheritdoc />
    public async Task<bool> ExistsActiveAsync(
        Guid userId,
        Guid memberTenantId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "TenantMembershipRepository.ExistsActiveAsync"
        );
        var now = DateTime.UtcNow;
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                m =>
                    !m.IsDeleted
                    && m.UserId == userId
                    && m.MemberTenantId == memberTenantId
                    && (m.ExpiresAt == null || m.ExpiresAt > now)
                    && !m.MemberTenant.IsDeleted
                    && m.MemberTenant.IsActive
                    && !m.MemberTenant.IsSuspended,
                ct
            );
    }
}
