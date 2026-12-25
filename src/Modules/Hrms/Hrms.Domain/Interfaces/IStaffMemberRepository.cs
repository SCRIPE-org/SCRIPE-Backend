using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// StaffMember repository interface
/// </summary>
public interface IStaffMemberRepository : IRepository<StaffMember, Guid>
{
    /// <summary>
    /// Get paginated list of staffMembers with optional search
    /// </summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    );

    /// <summary>Lookup-specific page with the resolved tenant predicate applied before count and paging.</summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default
    );

    /// <summary>Resolve a lookup row against the same registry-authorized tenant scope as paged search.</summary>
    Task<StaffMember?> GetLookupByIdAsync(
        Guid staffMemberId,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    );

    /// <summary>
    /// Scoped Employee Directory query supporting branch, department, and status filters.
    /// </summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? homeBranchId = null,
        Guid? primaryDepartmentId = null,
        string? status = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// FLS-filtered overload of <see cref="GetScopedPagedAsync"/> excluding restricted search columns.
    /// </summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedFilteredAsync(
        int page,
        int pageSize,
        string? search,
        Guid? homeBranchId,
        Guid? primaryDepartmentId,
        string? status,
        string? sortBy,
        string? sortDirection,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        bool includeEmail,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>?> GetDistinctHomeBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedHomeBranchIds,
        Guid? primaryDepartmentId,
        string? status,
        string? sortBy,
        string? sortDirection,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        bool includeEmail,
        CancellationToken ct = default
    ) =>
        GetScopedPagedFilteredAsync(
            page,
            pageSize,
            search,
            null,
            primaryDepartmentId,
            status,
            sortBy,
            sortDirection,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            includeEmail,
            ct
        );

    /// <summary>
    /// Generates or calculates the next sequential employee code for the specified tenant (e.g., EMP-000001).
    /// </summary>
    Task<string> GetNextEmployeeCodeAsync(Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if setting candidateManagerId as manager for staffMemberId would produce a circular dependency.
    /// </summary>
    Task<bool> CheckManagerCycleAsync(
        Guid staffMemberId,
        Guid candidateManagerId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks if a JobDefinition is currently referenced by any active or inactive staff member.
    /// </summary>
    Task<bool> IsJobDefinitionReferencedAsync(Guid jobDefinitionId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a JobGrade is currently referenced by any active or inactive staff member.
    /// </summary>
    Task<bool> IsJobGradeReferencedAsync(Guid jobGradeId, CancellationToken ct = default);

    /// <summary>
    /// Finds a staff member by employee code within the specified tenant.
    /// </summary>
    Task<StaffMember?> GetByCodeAsync(
        string employeeCode,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a list of staff members by their unique IDs.
    /// </summary>
    Task<IReadOnlyList<StaffMember>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns distinct non-empty <c>(TenantId, HomeBranchId)</c> pairs across the specified lookup-scoped
    /// tenants for operational branch filtering.
    /// </summary>
    Task<IReadOnlyList<(Guid TenantId, Guid BranchId)>> GetLookupDistinctBranchPairsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyList<(Guid TenantId, Guid BranchId)>>(
            Array.Empty<(Guid TenantId, Guid BranchId)>()
        );

    /// <summary>
    /// Lookup-specific page pushing both tenant scope and operational branch scope down into SQL
    /// before search, count, sort, and pagination.
    /// </summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedOperationalScopedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default
    ) =>
        Task.FromResult<(IReadOnlyList<StaffMember> Items, int TotalCount)>(
            (Array.Empty<StaffMember>(), 0)
        );

    /// <summary>
    /// Finds a non-deleted staff member in the given tenant linked to <paramref name="identityUserId"/>.
    /// </summary>
    Task<StaffMember?> GetByIdentityUserIdAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => Task.FromResult<StaffMember?>(null);

    /// <summary>
    /// Returns true if another non-deleted staff member in the same tenant already references <paramref name="identityUserId"/>.
    /// </summary>
    Task<bool> ExistsByIdentityUserIdAsync(
        Guid tenantId,
        Guid identityUserId,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    /// <summary>
    /// Returns true if another non-deleted staff member in the same tenant already uses <paramref name="email"/> (case-insensitive).
    /// </summary>
    Task<bool> ExistsByEmailAsync(
        Guid tenantId,
        string email,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    /// <summary>
    /// Returns true if another non-deleted staff member in the same tenant already uses normalized <paramref name="phone"/>.
    /// </summary>
    Task<bool> ExistsByPhoneAsync(
        Guid tenantId,
        string phone,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    /// <summary>
    /// Returns a descriptive blocker reason if the staff member has operational history
    /// (contracts, payroll, attendance, leaves, compensation, employment records, or documents)
    /// preventing deletion.
    /// </summary>
    Task<string?> FindDeletionBlockerReasonAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    ) => Task.FromResult<string?>(null);

    /// <summary>
    /// Overload that also checks string-keyed references (such as EmploymentRecord.StaffMemberId)
    /// using the caller's encrypted staff identifier.
    /// </summary>
    Task<string?> FindDeletionBlockerReasonAsync(
        Guid staffMemberId,
        string? staffMemberRefId,
        CancellationToken ct = default
    ) => FindDeletionBlockerReasonAsync(staffMemberId, ct);
}
