namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module read contract for active organizational team memberships owned by <c>OrganizationCore</c>.
/// Eliminates caller-supplied team IDs by resolving active, non-expired, non-revoked memberships server-side.
/// </summary>
public interface ITeamMembershipReader
{
    /// <summary>Returns all active team IDs in <paramref name="tenantId"/> of which <paramref name="userId"/> is a member.</summary>
    Task<IReadOnlySet<Guid>> GetMemberTeamIdsAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active team IDs in <paramref name="tenantId"/> where <paramref name="userId"/> is a team lead (<c>IsLead == true</c>).</summary>
    Task<IReadOnlySet<Guid>> GetLedTeamIdsAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active member user IDs belonging to teams led by <paramref name="leadUserId"/> in <paramref name="tenantId"/>.</summary>
    Task<IReadOnlySet<Guid>> GetLedTeamMemberUserIdsAsync(
        Guid tenantId,
        Guid leadUserId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active member user IDs belonging to <paramref name="teamId"/> in <paramref name="tenantId"/>.</summary>
    Task<IReadOnlySet<Guid>> GetTeamMemberUserIdsAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    );

    /// <summary>Returns the active lead user ID for <paramref name="teamId"/> in <paramref name="tenantId"/>, if one exists.</summary>
    Task<Guid?> GetTeamLeadUserIdAsync(Guid tenantId, Guid teamId, CancellationToken ct = default);
}
