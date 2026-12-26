using Core.Application.Common;

namespace Core.Application.Abstractions.Personnel;

/// <summary>
/// Backing directory source providing neutral personnel summaries.
/// </summary>
public enum PersonnelSource
{
    Hrms = 0,
    Contacts = 1,
}

/// <summary>
/// Minimal, tenant-scoped personnel fact shared across modules without importing Hrms
/// or PartyKernel persistence models.
/// </summary>
public sealed record PersonnelSummary(
    Guid PersonnelId,
    Guid TenantId,
    string FullName,
    string? Email,
    bool IsActive,
    PersonnelSource Source,
    Guid? IdentityUserId = null,
    Guid? ContactId = null,
    Guid? PrimaryBranchId = null
);

/// <summary>
/// Capability-neutral cross-module personnel directory contract. Dispatches to HRMS when
/// deployed and enabled for the tenant, or falls back to PartyKernel + OrganizationCore.
/// </summary>
public interface IPersonnelDirectoryReader
{
    Task<Result<PersonnelSummary>> GetByIdAsync(
        Guid tenantId,
        Guid personnelId,
        CancellationToken ct = default
    );

    Task<IReadOnlyDictionary<Guid, PersonnelSummary>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    );

    /// <summary>Returns current home and assigned branches keyed by staff record, independent of login eligibility.
    /// Contacts has no HRMS assignments and returns an empty dictionary.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetActiveBranchIdsByPersonnelAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    );

    Task<Guid?> GetActivePersonnelIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    );

    Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<PersonnelSummary>> SearchActiveAsync(
        Guid tenantId,
        string? search = null,
        Guid? branchId = null,
        int pageSize = 20,
        CancellationToken ct = default
    );
}

/// <summary>
/// Module-owned backing source for <see cref="IPersonnelDirectoryReader"/>.
/// </summary>
public interface IPersonnelDirectorySource : IPersonnelDirectoryReader
{
    PersonnelSource Source { get; }
    string? RequiredFeatureFlag { get; }
}
