using Core.Domain.Specifications;
using Core.Domain.Utilities;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// StaffMember repository implementation
/// </summary>
public partial class StaffMemberRepository : Repository<StaffMember, Guid>, IStaffMemberRepository
{
    public StaffMemberRepository(HrmsDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            tenantIds: null,
            includePlatformRows: true,
            emailSearchAliases: null,
            useResolvedLookupScope: false,
            ct
        );

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            tenantIds,
            includePlatformRows,
            emailSearchAliases,
            useResolvedLookupScope: true,
            ct
        );

    public async Task<StaffMember?> GetLookupByIdAsync(
        Guid staffMemberId,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<StaffMember>()
            .IgnoreQueryFilters()
            .Where(staff => !staff.IsDeleted)
            .AsNoTracking();

        if (tenantIds is not null)
        {
            if (tenantIds.Count == 0)
            {
                return null;
            }

            query = query.Where(staff =>
                staff.TenantId.HasValue && tenantIds.Contains(staff.TenantId.Value)
            );
        }
        else if (includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId == null);
        }
        else
        {
            return null;
        }

        return await query.FirstOrDefaultAsync(staff => staff.Id == staffMemberId, ct);
    }

    private async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases,
        bool useResolvedLookupScope,
        CancellationToken ct
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = useResolvedLookupScope
            ? Context
                .Set<StaffMember>()
                .IgnoreQueryFilters()
                .Where(staff => !staff.IsDeleted)
                .AsNoTracking()
            : AsNoTracking().Where(new NotDeletedSpec<StaffMember>());

        if (tenantIds is not null)
        {
            query = query.Where(staff =>
                staff.TenantId.HasValue && tenantIds.Contains(staff.TenantId.Value)
            );
        }
        else if (useResolvedLookupScope && includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId == null);
        }
        else if (useResolvedLookupScope)
        {
            return (Array.Empty<StaffMember>(), 0);
        }
        else if (!includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId.HasValue);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new StaffMemberSearchSpec(search, emailSearchAliases));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<StaffMember>(), totalCount);
        }

        // Column sort is opt-in via sortBy/sortDirection (F-85). An unset or
        // unrecognized sortBy preserves the original default order exactly, so
        // this stays additive for any existing caller that omits both params.
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "fullname" or "name" => descending
                ? query
                    .OrderByDescending(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id),
            "firstname" => descending
                ? query.OrderByDescending(e => e.FirstName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            "lastname" => descending
                ? query.OrderByDescending(e => e.LastName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            "email" => descending
                ? query.OrderByDescending(e => e.Email).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Email).ThenBy(e => e.Id),
            "phone" => descending
                ? query.OrderByDescending(e => e.Phone).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Phone).ThenBy(e => e.Id),
            "status" => descending
                ? query
                    .OrderByDescending(e => e.IsActive)
                    .ThenBy(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.IsActive)
                    .ThenByDescending(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id),
            "jobtitle" => descending
                ? query.OrderByDescending(e => e.JobTitle).ThenBy(e => e.Id)
                : query.OrderBy(e => e.JobTitle).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };

        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? homeBranchId = null,
        Guid? primaryDepartmentId = null,
        string? status = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    ) =>
        GetScopedPagedCoreAsync(
            page,
            pageSize,
            search,
            homeBranchId,
            allowedHomeBranchIds: null,
            primaryDepartmentId,
            status,
            sortBy,
            sortDirection,
            includeFullName: true,
            includeFirstName: true,
            includeLastName: true,
            includeEmployeeCode: true,
            includeEmail: true,
            ct
        );

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedFilteredAsync(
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
    ) =>
        GetScopedPagedCoreAsync(
            page,
            pageSize,
            search,
            homeBranchId,
            allowedHomeBranchIds: null,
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

    public async Task<IReadOnlyList<Guid>?> GetDistinctHomeBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(new NotDeletedSpec<StaffMember>())
            .Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
            .Select(s => s.HomeBranchId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedByBranchesAsync(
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
        GetScopedPagedCoreAsync(
            page,
            pageSize,
            search,
            homeBranchId: null,
            allowedHomeBranchIds,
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

    private async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetScopedPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        Guid? homeBranchId,
        IReadOnlyCollection<Guid>? allowedHomeBranchIds,
        Guid? primaryDepartmentId,
        string? status,
        string? sortBy,
        string? sortDirection,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        bool includeEmail,
        CancellationToken ct
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<StaffMember>());

        if (homeBranchId.HasValue && homeBranchId.Value != Guid.Empty)
        {
            query = query.Where(s => s.HomeBranchId == homeBranchId.Value);
        }
        else if (allowedHomeBranchIds is not null)
        {
            if (allowedHomeBranchIds.Count == 0)
            {
                return (Array.Empty<StaffMember>(), 0);
            }

            query = query.Where(s =>
                s.HomeBranchId.HasValue && allowedHomeBranchIds.Contains(s.HomeBranchId.Value)
            );
        }

        if (primaryDepartmentId.HasValue && primaryDepartmentId.Value != Guid.Empty)
        {
            query = query.Where(s => s.PrimaryDepartmentId == primaryDepartmentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var now = DateTime.UtcNow.Date;
            query = status.Trim().ToLowerInvariant() switch
            {
                "active" => query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > now)
                    && s.HireDate.Date <= now
                ),
                "probation" => query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > now)
                    && s.ProbationEndDate.HasValue
                    && s.ProbationEndDate.Value.Date >= now
                    && s.ProbationOutcome != "Passed"
                    && s.ProbationOutcome != "Failed"
                ),
                "pendingstart" => query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > now)
                    && s.HireDate.Date > now
                ),
                "inactive" or "ended" or "terminated" => query.Where(s =>
                    !s.IsActive || (s.EndDate.HasValue && s.EndDate.Value.Date <= now)
                ),
                _ => query,
            };
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(
                new StaffMemberSearchSpec(
                    search,
                    emailSearchAliases: null,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    includeEmail
                )
            );
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<StaffMember>(), totalCount);
        }

        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "employeecode" => descending
                ? query.OrderByDescending(e => e.EmployeeCode).ThenBy(e => e.Id)
                : query.OrderBy(e => e.EmployeeCode).ThenBy(e => e.Id),
            "fullname" or "name" => descending
                ? query
                    .OrderByDescending(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id),
            "firstname" => descending
                ? query.OrderByDescending(e => e.FirstName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            "lastname" => descending
                ? query.OrderByDescending(e => e.LastName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            "email" => descending
                ? query.OrderByDescending(e => e.Email).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Email).ThenBy(e => e.Id),
            "phone" => descending
                ? query.OrderByDescending(e => e.Phone).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Phone).ThenBy(e => e.Id),
            "status" => descending
                ? query
                    .OrderByDescending(e => e.IsActive)
                    .ThenBy(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.IsActive)
                    .ThenByDescending(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id),
            "jobtitle" => descending
                ? query.OrderByDescending(e => e.JobTitle).ThenBy(e => e.Id)
                : query.OrderBy(e => e.JobTitle).ThenBy(e => e.Id),
            "hiredate" => descending
                ? query.OrderByDescending(e => e.HireDate).ThenBy(e => e.Id)
                : query.OrderBy(e => e.HireDate).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };

        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<string> GetNextEmployeeCodeAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Query all existing codes for this tenant (even soft-deleted, so codes are never reused)
        var codes = await Context
            .Set<StaffMember>()
            .IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && !string.IsNullOrEmpty(s.EmployeeCode))
            .Select(s => s.EmployeeCode)
            .ToListAsync(ct);

        var existingCodes = new HashSet<string>(codes, StringComparer.OrdinalIgnoreCase);
        var maxNumber = 0;
        foreach (var code in codes)
        {
            if (code.StartsWith("EMP-", StringComparison.OrdinalIgnoreCase))
            {
                var suffix = code[4..];
                // Only consider standard 6-digit sequential employee codes (EMP-000001 to EMP-999999).
                // Non-standard legacy codes (e.g. EMP-A1B2C3D4 or alphanumeric imports) must not distort the sequence.
                if (suffix.Length == 6 && int.TryParse(suffix, out var num) && num > maxNumber)
                {
                    maxNumber = num;
                }
            }
        }

        var nextNum = maxNumber + 1;
        var candidate = $"EMP-{nextNum:D6}";
        while (existingCodes.Contains(candidate))
        {
            nextNum++;
            candidate = $"EMP-{nextNum:D6}";
        }

        return candidate;
    }

    public async Task<bool> CheckManagerCycleAsync(
        Guid staffMemberId,
        Guid candidateManagerId,
        CancellationToken ct = default
    )
    {
        if (staffMemberId == candidateManagerId)
        {
            return true;
        }

        var currentManagerId = (Guid?)candidateManagerId;
        var visited = new HashSet<Guid> { staffMemberId };
        var maxDepth = 50;

        while (currentManagerId.HasValue && maxDepth-- > 0)
        {
            if (!visited.Add(currentManagerId.Value))
            {
                return true; // Cycle detected
            }

            var manager = await Context
                .Set<StaffMember>()
                .AsNoTracking()
                .Where(s => s.Id == currentManagerId.Value)
                .Select(s => new { s.DirectManagerId })
                .FirstOrDefaultAsync(ct);

            if (manager is null)
            {
                break;
            }

            currentManagerId = manager.DirectManagerId;
        }

        return false;
    }

    public Task<bool> IsJobDefinitionReferencedAsync(
        Guid jobDefinitionId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(new NotDeletedSpec<StaffMember>())
            .AnyAsync(s => s.JobDefinitionId == jobDefinitionId, ct);
    }

    public Task<bool> IsJobGradeReferencedAsync(Guid jobGradeId, CancellationToken ct = default)
    {
        return Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(new NotDeletedSpec<StaffMember>())
            .AnyAsync(s => s.JobGradeId == jobGradeId, ct);
    }

    public Task<StaffMember?> GetByCodeAsync(
        string employeeCode,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId
                && s.EmployeeCode.ToLower() == employeeCode.ToLower()
                && !s.IsDeleted
            )
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<StaffMember>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var idList = ids.Distinct().ToList();
        return await Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(s => idList.Contains(s.Id) && !s.IsDeleted)
            .ToListAsync(ct);
    }

    public Task<bool> ExistsByIdentityUserIdAsync(
        Guid tenantId,
        Guid identityUserId,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId && s.IdentityUserId == identityUserId && !s.IsDeleted
            );

        if (excludeStaffMemberId.HasValue)
        {
            query = query.Where(s => s.Id != excludeStaffMemberId.Value);
        }

        return query.AnyAsync(ct);
    }

    public Task<bool> ExistsByEmailAsync(
        Guid tenantId,
        string email,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    )
    {
        var normalized = email.Trim().ToLowerInvariant();
        var query = Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId
                && !s.IsDeleted
                && s.Email != null
                && s.Email.ToLower() == normalized
            );

        if (excludeStaffMemberId.HasValue)
        {
            query = query.Where(s => s.Id != excludeStaffMemberId.Value);
        }

        return query.AnyAsync(ct);
    }

    public Task<bool> ExistsByPhoneAsync(
        Guid tenantId,
        string phone,
        Guid? excludeStaffMemberId = null,
        CancellationToken ct = default
    )
    {
        var candidates = EgyptPhoneAndNationalIdValidator.GetEquivalentPhoneCandidates(phone);
        if (candidates.Count == 0)
        {
            return Task.FromResult(false);
        }

        var query = Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId
                && !s.IsDeleted
                && s.Phone != null
                && candidates.Contains(s.Phone)
            );

        if (excludeStaffMemberId.HasValue)
        {
            query = query.Where(s => s.Id != excludeStaffMemberId.Value);
        }

        return query.AnyAsync(ct);
    }

    public Task<string?> FindDeletionBlockerReasonAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    ) => FindDeletionBlockerReasonAsync(staffMemberId, staffMemberRefId: null, ct);

    public async Task<string?> FindDeletionBlockerReasonAsync(
        Guid staffMemberId,
        string? staffMemberRefId,
        CancellationToken ct = default
    )
    {
        var reasons = new List<string>();

        if (
            await Context
                .Set<EmploymentContract>()
                .AsNoTracking()
                .AnyAsync(c => !c.IsDeleted && c.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("employment contracts");
        }

        if (
            await Context
                .Set<PayrollEmployeeResult>()
                .AsNoTracking()
                .AnyAsync(p => !p.IsDeleted && p.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("payroll results");
        }

        if (
            await Context
                .Set<AttendanceRecord>()
                .AsNoTracking()
                .AnyAsync(a => !a.IsDeleted && a.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("attendance records");
        }

        if (
            await Context
                .Set<LeaveRequest>()
                .AsNoTracking()
                .AnyAsync(l => !l.IsDeleted && l.StaffMemberId == staffMemberId, ct)
            || await Context
                .Set<LeaveBalance>()
                .AsNoTracking()
                .AnyAsync(b => !b.IsDeleted && b.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("leave records");
        }

        if (
            await Context
                .Set<CompensationRecord>()
                .AsNoTracking()
                .AnyAsync(c => !c.IsDeleted && c.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("compensation records");
        }

        var rawStaffId = staffMemberId.ToString();
        if (
            await Context
                .Set<EmploymentRecord>()
                .AsNoTracking()
                .AnyAsync(
                    r =>
                        !r.IsDeleted
                        && (
                            r.StaffMemberId == rawStaffId
                            || (staffMemberRefId != null && r.StaffMemberId == staffMemberRefId)
                        ),
                    ct
                )
        )
        {
            reasons.Add("employment records");
        }

        if (
            await Context
                .Set<StaffDocument>()
                .AsNoTracking()
                .AnyAsync(d => !d.IsDeleted && d.StaffMemberId == staffMemberId, ct)
        )
        {
            reasons.Add("staff documents");
        }

        if (reasons.Count == 0)
        {
            return null;
        }

        return $"Cannot delete employee because linked {string.Join(", ", reasons)} exist. Terminate or deactivate the employee instead to preserve history.";
    }

    public Task<StaffMember?> GetByIdentityUserIdAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) =>
        Context
            .Set<StaffMember>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.TenantId == tenantId && s.IdentityUserId == identityUserId && !s.IsDeleted,
                ct
            );
}
