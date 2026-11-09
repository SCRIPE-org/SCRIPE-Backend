using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="TenantMembership"/> — cross-tenant access grants for admins.
/// </summary>
public class TenantMembershipRepository
    : Repository<TenantMembership, Guid>,
        ITenantMembershipRepository
{
    public TenantMembershipRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<TenantMembership>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(m =>
                m.AdminId == adminId && (m.ExpiresAt == null || m.ExpiresAt > DateTime.UtcNow)
            )
            .ToListAsync(ct);

    public async Task<TenantMembership?> GetByAdminAndTenantAsync(
        Guid adminId,
        Guid memberTenantId,
        CancellationToken ct = default
    ) =>
        await AsQueryable()
            .FirstOrDefaultAsync(
                m => m.AdminId == adminId && m.MemberTenantId == memberTenantId,
                ct
            );

    public async Task<bool> ExistsActiveAsync(
        Guid adminId,
        Guid memberTenantId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(
                m =>
                    m.AdminId == adminId
                    && m.MemberTenantId == memberTenantId
                    && (m.ExpiresAt == null || m.ExpiresAt > DateTime.UtcNow),
                ct
            );
}
