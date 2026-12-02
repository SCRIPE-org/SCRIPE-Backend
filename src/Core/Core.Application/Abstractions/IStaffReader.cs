using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped Staff fact needed by other modules. Never Hrms's StaffMember
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record StaffSummary(
    Guid StaffId,
    Guid TenantId,
    string FullName,
    string? Email,
    bool IsActive,
    Guid? IdentityUserId = null
);

/// <summary>
/// Cross-module read access to Hrms's StaffMember aggregate.
///
/// Hrms is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="staffId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe).
/// </summary>
public interface IStaffReader
{
    Task<Result<StaffSummary>> GetByIdAsync(
        Guid tenantId,
        Guid staffId,
        CancellationToken ct = default
    );

    /// <summary>Resolves a unique active staff link for an authenticated Identity actor in this tenant.</summary>
    Task<Guid?> GetActiveStaffIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves active organization unit identifiers currently assigned to the staff profile linked to
    /// <paramref name="identityUserId"/> in <paramref name="tenantId"/> (e.g., for branch-scope resolution).
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());
}
