using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="TeamMembership"/>.
/// </summary>
public sealed class TeamMembershipRepository
    : Repository<TeamMembership, Guid>,
        ITeamMembershipRepository
{
    public TeamMembershipRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<TeamMembership>> GetByTeamIdAsync(
        Guid teamId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<TeamMembership>()
            .AsNoTracking()
            .Where(m => m.TeamId == teamId && !m.IsDeleted && m.RevokedAtUtc == null)
            .OrderByDescending(m => m.IsLead)
            .ThenBy(m => m.ValidFromUtc)
            .ToListAsync(ct);

    public async Task<TeamMembership?> GetByTeamAndAdminAsync(
        Guid teamId,
        Guid adminId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<TeamMembership>()
            .FirstOrDefaultAsync(
                m => m.TeamId == teamId && m.AdminId == adminId && !m.IsDeleted,
                ct
            );
}
