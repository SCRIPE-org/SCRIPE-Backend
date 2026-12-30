using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Repository contract for managing <see cref="TeamMembership"/> assignments within a tenant.
/// </summary>
public interface ITeamMembershipRepository : IRepository<TeamMembership, Guid>
{
    Task<IReadOnlyList<TeamMembership>> GetByTeamIdAsync(
        Guid teamId,
        CancellationToken ct = default
    );

    Task<TeamMembership?> GetByTeamAndUserAsync(
        Guid teamId,
        Guid userId,
        CancellationToken ct = default
    );
}
