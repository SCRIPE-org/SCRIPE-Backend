namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module read contract for active organizational team memberships owned by <c>OrganizationCore</c>.
/// Eliminates caller-supplied team IDs by resolving active, non-expired, non-revoked memberships server-side.
/// </summary>
public interface ITeamMembershipReader
{
    /// <summary>Returns all active team IDs in <paramref name="tenantId"/> of which <paramref name="adminId"/> is a member.</summary>
    Task<IReadOnlySet<Guid>> GetMemberTeamIdsAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active team IDs in <paramref name="tenantId"/> where <paramref name="adminId"/> is a team lead (<c>IsLead == true</c>).</summary>
    Task<IReadOnlySet<Guid>> GetLedTeamIdsAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active member admin IDs belonging to teams led by <paramref name="leadAdminId"/> in <paramref name="tenantId"/>.</summary>
    Task<IReadOnlySet<Guid>> GetLedTeamMemberAdminIdsAsync(
        Guid tenantId,
        Guid leadAdminId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active member admin IDs belonging to <paramref name="teamId"/> in <paramref name="tenantId"/>.</summary>
    Task<IReadOnlySet<Guid>> GetTeamMemberAdminIdsAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    );

    /// <summary>Returns the active lead admin ID for <paramref name="teamId"/> in <paramref name="tenantId"/>, if one exists.</summary>
    Task<Guid?> GetTeamLeadAdminIdAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    );
}
