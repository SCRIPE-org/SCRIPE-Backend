using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="ScopeGrant"/> — ad-hoc per-admin scope overrides.
/// </summary>
public class ScopeGrantRepository : Repository<ScopeGrant, Guid>, IScopeGrantRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="ScopeGrantRepository"/>.
    /// </summary>
    public ScopeGrantRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<ScopeGrant?> GetActiveGrantAsync(
        Guid adminId,
        Guid permissionId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(g =>
                g.AdminId == adminId
                && g.PermissionId == permissionId
                && !g.IsRevoked
                && (g.ExpiresAt == null || g.ExpiresAt > DateTime.UtcNow)
            )
            .OrderByDescending(g => g.GrantedAt)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScopeGrant>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(g =>
                g.AdminId == adminId
                && !g.IsRevoked
                && (g.ExpiresAt == null || g.ExpiresAt > DateTime.UtcNow)
            )
            .ToListAsync(ct);
}
