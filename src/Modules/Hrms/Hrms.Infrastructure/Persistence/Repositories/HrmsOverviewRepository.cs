using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public partial class HrmsOverviewRepository : IHrmsOverviewRepository
{
    private readonly HrmsDbContext _context;

    public HrmsOverviewRepository(HrmsDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Guid>?> GetDistinctStaffBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await _context
            .StaffMembers.AsNoTracking()
            .Where(s =>
                !s.IsDeleted && s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty
            )
            .Select(s => s.HomeBranchId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public Task<HrmsOverviewRawData> GetOverviewDataAsync(
        DateOnly asOfDate,
        Guid? branchId,
        CancellationToken ct = default
    ) => GetOverviewDataCoreAsync(asOfDate, branchId, allowedBranchIds: null, ct);

    public Task<HrmsOverviewRawData> GetOverviewDataByBranchesAsync(
        DateOnly asOfDate,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) => GetOverviewDataCoreAsync(asOfDate, branchId: null, allowedBranchIds, ct);

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            departmentId,
            status,
            includeFullName: true,
            includeFirstName: true,
            includeLastName: true,
            includeEmployeeCode: true,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusFilteredAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId: null,
            allowedBranchIds,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusSortedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(
        List<WorkforceCensusRow> Items,
        int TotalCount
    )> GetWorkforceCensusCoreAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var query = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(s => s.HomeBranchId == branchId.Value);
        }
        else if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (new List<WorkforceCensusRow>(), 0);
            }

            query = query.Where(s =>
                s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
            );
        }

        if (departmentId.HasValue)
        {
            query = query.Where(s => s.PrimaryDepartmentId == departmentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmed = search.Trim();
            query = query.Where(s =>
                (includeFullName && s.FullName != null && s.FullName.Contains(trimmed))
                || (includeFirstName && s.FirstName.Contains(trimmed))
                || (includeLastName && s.LastName.Contains(trimmed))
                || (includeEmployeeCode && s.EmployeeCode.Contains(trimmed))
            );
        }

        var today = DateTime.UtcNow.Date;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToLowerInvariant();
            if (normalizedStatus == "ended")
            {
                query = query.Where(s =>
                    !s.IsActive || (s.EndDate.HasValue && s.EndDate.Value.Date <= today)
                );
            }
            else if (normalizedStatus == "pendingstart")
            {
                query = query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                    && s.HireDate.Date > today
                );
            }
            else if (normalizedStatus == "active")
            {
                query = query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                    && s.HireDate.Date <= today
                );
            }
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<StaffMember> orderedCensus = SortCriteriaHelper.NormalizeKey(
            sortBy
        ) switch
        {
            "employeecode" => descending
                ? query.OrderByDescending(s => s.EmployeeCode)
                : query.OrderBy(s => s.EmployeeCode),
            "fullname" => descending
                ? query.OrderByDescending(s =>
                    !string.IsNullOrEmpty(s.FullName) ? s.FullName : s.FirstName + " " + s.LastName
                )
                : query.OrderBy(s =>
                    !string.IsNullOrEmpty(s.FullName) ? s.FullName : s.FirstName + " " + s.LastName
                ),
            "jobtitle" => descending
                ? query.OrderByDescending(s => s.JobTitle)
                : query.OrderBy(s => s.JobTitle),
            "hiredate" => descending
                ? query.OrderByDescending(s => s.HireDate)
                : query.OrderBy(s => s.HireDate),
            "status" => descending
                ? query.OrderByDescending(s =>
                    s.IsActive && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                        ? (s.HireDate.Date > today ? 1 : 0)
                        : 2
                )
                : query.OrderBy(s =>
                    s.IsActive && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                        ? (s.HireDate.Date > today ? 1 : 0)
                        : 2
                ),
            _ => query.OrderBy(s => s.EmployeeCode),
        };

        var rows = await orderedCensus
            .ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.EmployeeCode,
                s.FirstName,
                s.LastName,
                s.FullName,
                s.JobTitle,
                s.JobGradeId,
                s.HomeBranchId,
                s.PrimaryDepartmentId,
                s.HireDate,
                s.EndDate,
                s.IsActive,
            })
            .ToListAsync(ct);

        var gradeIds = rows.Where(r => r.JobGradeId.HasValue)
            .Select(r => r.JobGradeId!.Value)
            .Distinct()
            .ToList();
        var gradeNames = await _context
            .JobGrades.AsNoTracking()
            .Where(g => !g.IsDeleted && gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Label, ct);

        var items = rows.Select(r =>
            {
                string computedStatus = "Active";
                if (!r.IsActive || (r.EndDate.HasValue && r.EndDate.Value.Date <= today))
                {
                    computedStatus = "Ended";
                }
                else if (r.HireDate.Date > today)
                {
                    computedStatus = "PendingStart";
                }

                return new WorkforceCensusRow(
                    r.Id,
                    r.EmployeeCode,
                    r.FirstName,
                    r.LastName,
                    r.JobTitle,
                    r.JobGradeId,
                    r.JobGradeId.HasValue
                    && gradeNames.TryGetValue(r.JobGradeId.Value, out var gName)
                        ? gName
                        : null,
                    r.HomeBranchId,
                    r.PrimaryDepartmentId,
                    r.HireDate,
                    computedStatus,
                    r.FullName
                );
            })
            .ToList();

        return (items, totalCount);
    }

    public Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId,
            allowedBranchIds: null,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(
        List<ExpiringContractRow> Items,
        int TotalCount
    )> GetExpiringContractsByBranchesAsync(
        int page,
        int pageSize,
        int daysAhead,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId: null,
            allowedBranchIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsSortedAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId,
            allowedBranchIds,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(
        List<ExpiringContractRow> Items,
        int TotalCount
    )> GetExpiringContractsCoreAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var today = DateTime.UtcNow.Date;
        var maxEndDate = today.AddDays(daysAhead);

        var query = _context
            .EmploymentContracts.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.Status == EmploymentContractStatus.Active
                && c.EndDate.HasValue
                && c.EndDate.Value.Date >= today
                && c.EndDate.Value.Date <= maxEndDate
            );

        var staffLookupQuery = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);
        if (branchId.HasValue)
        {
            staffLookupQuery = staffLookupQuery.Where(s => s.HomeBranchId == branchId.Value);
            var validStaffIds = await staffLookupQuery.Select(s => s.Id).ToListAsync(ct);
            query = query.Where(c => validStaffIds.Contains(c.StaffMemberId));
        }
        else if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (new List<ExpiringContractRow>(), 0);
            }

            staffLookupQuery = staffLookupQuery.Where(s =>
                s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
            );
            var validStaffIds = await staffLookupQuery.Select(s => s.Id).ToListAsync(ct);
            query = query.Where(c => validStaffIds.Contains(c.StaffMemberId));
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<EmploymentContract> orderedContracts = SortCriteriaHelper.NormalizeKey(
            sortBy
        ) switch
        {
            "contractnumber" => descending
                ? query.OrderByDescending(c => c.ContractNumber)
                : query.OrderBy(c => c.ContractNumber),
            "staffname" => descending
                ? query.OrderByDescending(c =>
                    _context
                        .StaffMembers.Where(s => s.Id == c.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                )
                : query.OrderBy(c =>
                    _context
                        .StaffMembers.Where(s => s.Id == c.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                ),
            "contracttype" => descending
                ? query.OrderByDescending(c => c.ContractType)
                : query.OrderBy(c => c.ContractType),
            "startdate" => descending
                ? query.OrderByDescending(c => c.StartDate)
                : query.OrderBy(c => c.StartDate),
            "enddate" or "daysremaining" => descending
                ? query.OrderByDescending(c => c.EndDate)
                : query.OrderBy(c => c.EndDate),
            "status" => descending
                ? query.OrderByDescending(c => c.Status)
                : query.OrderBy(c => c.Status),
            _ => query.OrderBy(c => c.EndDate),
        };

        var rawContracts = await orderedContracts
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.ContractNumber,
                c.StaffMemberId,
                ContractType = c.ContractType.ToString(),
                c.StartDate,
                c.EndDate,
                Status = c.Status.ToString(),
            })
            .ToListAsync(ct);

        var staffIds = rawContracts.Select(c => c.StaffMemberId).Distinct().ToList();
        var staffInfo = await _context
            .StaffMembers.AsNoTracking()
            .Where(s => !s.IsDeleted && staffIds.Contains(s.Id))
            .ToDictionaryAsync(
                s => s.Id,
                s => new
                {
                    s.FirstName,
                    s.LastName,
                    s.HomeBranchId,
                },
                ct
            );

        var items = rawContracts
            .Select(c =>
            {
                staffInfo.TryGetValue(c.StaffMemberId, out var s);
                var fName = s?.FirstName ?? "Unknown";
                var lName = s?.LastName ?? "Staff";
                var bId = s?.HomeBranchId;
                var daysRemaining = c.EndDate.HasValue ? (c.EndDate.Value.Date - today).Days : 0;

                return new ExpiringContractRow(
                    c.Id,
                    c.ContractNumber,
                    c.StaffMemberId,
                    fName,
                    lName,
                    bId,
                    c.ContractType,
                    c.StartDate,
                    c.EndDate,
                    daysRemaining,
                    c.Status
                );
            })
            .ToList();

        return (items, totalCount);
    }
}
