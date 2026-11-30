namespace Academy.Application.Security;

/// <summary>
/// Resolves server-side staff assignment boundaries for Academy handlers so coaches
/// without tenant-wide or view-all grants only inspect or act within their assigned groups,
/// sessions, rosters, trials, and enrollments.
/// </summary>
public interface IAcademyAssignmentScopeGuard
{
    /// <summary>
    /// Returns true when the current user is restricted to explicitly assigned Academy entities
    /// rather than holding an expanded tenant-wide or branch-wide permission scope.
    /// </summary>
    bool IsAssignmentRestricted(
        string permission,
        string? expansionPermission = SessionAccessPolicy.ViewAll
    );

    /// <summary>
    /// Resolves the active HRMS staff member identifier for the authenticated user within <paramref name="tenantId"/>.
    /// </summary>
    Task<Guid?> GetCurrentStaffMemberIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Returns all active group IDs assigned to the current staff member.</summary>
    Task<IReadOnlyList<Guid>> GetAssignedGroupIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Returns all active athlete IDs enrolled in groups coached by the current staff member.</summary>
    Task<IReadOnlySet<Guid>> GetAssignedAthleteIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Returns true when the current staff member is actively assigned to <paramref name="groupId"/>.</summary>
    Task<bool> IsAssignedCoachForGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken ct = default
    );

    /// <summary>Returns true when the current staff member is assigned to <paramref name="sessionId"/>.</summary>
    Task<bool> IsAssignedCoachForSessionAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct = default
    );

    /// <summary>Returns true when the current staff member coaches an active group containing <paramref name="athleteId"/>.</summary>
    Task<bool> IsAssignedCoachForAthleteAsync(
        Guid tenantId,
        Guid athleteId,
        CancellationToken ct = default
    );

    /// <summary>Returns true when the current staff member coaches an active group linked to <paramref name="enrollmentId"/>.</summary>
    Task<bool> IsAssignedCoachForEnrollmentAsync(
        Guid tenantId,
        Guid enrollmentId,
        CancellationToken ct = default
    );

    /// <summary>Returns true when the current staff member is the evaluating coach or coaches an offering for <paramref name="trialId"/>.</summary>
    Task<bool> IsAssignedCoachForTrialAsync(
        Guid tenantId,
        Guid trialId,
        CancellationToken ct = default
    );
}
