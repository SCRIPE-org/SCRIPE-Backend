using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public sealed class HrmsProjectRepository(HrmsDbContext db) : IHrmsProjectRepository
{
    public Task<HrmsProject?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.HrmsProjects
            .Include(p => p.ProjectManager)
            .Include(p => p.Sites.Where(s => !s.IsDeleted))
            .Include(p => p.Assignments.Where(a => !a.IsDeleted && a.IsActive))
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);

    public Task<HrmsProject?> GetByCodeAsync(
        Guid tenantId,
        string code,
        CancellationToken ct = default
    )
    {
        var normalized = code.Trim().ToUpperInvariant();
        return db.HrmsProjects.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Code.ToUpper() == normalized && !p.IsDeleted,
            ct
        );
    }

    public async Task<IReadOnlyList<HrmsProject>> ListAsync(
        string? search = null,
        HrmsProjectStatus? status = null,
        Guid? branchId = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default
    )
    {
        var query = ApplyFilters(search, status, branchId);
        return await query
            .Include(p => p.ProjectManager)
            .Include(p => p.Sites.Where(s => !s.IsDeleted))
            .Include(p => p.Assignments.Where(a => !a.IsDeleted && a.IsActive))
            .OrderByDescending(p => p.CreatedAt)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Clamp(pageSize, 1, 200))
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public Task<int> CountAsync(
        string? search = null,
        HrmsProjectStatus? status = null,
        Guid? branchId = null,
        CancellationToken ct = default
    ) => ApplyFilters(search, status, branchId).CountAsync(ct);

    public async Task<bool> HasBlockingChildrenAsync(Guid projectId, CancellationToken ct = default)
    {
        if (
            await db.ConstructionSites.AnyAsync(
                s => s.ProjectId == projectId && !s.IsDeleted,
                ct
            )
        )
            return true;
        if (
            await db.ProjectStaffAssignments.AnyAsync(
                a => a.ProjectId == projectId && !a.IsDeleted,
                ct
            )
        )
            return true;
        if (
            await db.ProjectLabourCostLines.AnyAsync(
                l => l.ProjectId == projectId && !l.IsDeleted,
                ct
            )
        )
            return true;
        return await db.DailyWageAttendanceEntries.AnyAsync(
            d => d.ProjectId == projectId && !d.IsDeleted,
            ct
        );
    }

    public async Task AddAsync(HrmsProject project, CancellationToken ct = default) =>
        await db.HrmsProjects.AddAsync(project, ct);

    public Task UpdateAsync(HrmsProject project, CancellationToken ct = default)
    {
        db.HrmsProjects.Update(project);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(HrmsProject project, CancellationToken ct = default)
    {
        project.IsDeleted = true;
        db.HrmsProjects.Update(project);
        return Task.CompletedTask;
    }

    private IQueryable<HrmsProject> ApplyFilters(
        string? search,
        HrmsProjectStatus? status,
        Guid? branchId
    )
    {
        var query = db.HrmsProjects.Where(p => !p.IsDeleted);
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);
        if (branchId.HasValue)
            query = query.Where(p => p.BranchId == branchId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Code.ToLower().Contains(term)
                || p.Name.ToLower().Contains(term)
                || (p.NameAr != null && p.NameAr.ToLower().Contains(term))
                || (p.ClientName != null && p.ClientName.ToLower().Contains(term))
            );
        }
        return query;
    }
}

public sealed class ConstructionSiteRepository(HrmsDbContext db) : IConstructionSiteRepository
{
    public Task<ConstructionSite?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.ConstructionSites
            .Include(s => s.Project)
            .Include(s => s.SiteSupervisor)
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

    public Task<ConstructionSite?> GetByCodeAsync(
        Guid tenantId,
        string code,
        CancellationToken ct = default
    )
    {
        var normalized = code.Trim().ToUpperInvariant();
        return db.ConstructionSites.FirstOrDefaultAsync(
            s => s.TenantId == tenantId && s.Code.ToUpper() == normalized && !s.IsDeleted,
            ct
        );
    }

    public async Task<IReadOnlyList<ConstructionSite>> ListAsync(
        Guid? projectId = null,
        ConstructionSiteStatus? status = null,
        Guid? branchId = null,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = db.ConstructionSites
            .Include(s => s.Project)
            .Include(s => s.SiteSupervisor)
            .Where(s => !s.IsDeleted);
        if (projectId.HasValue)
            query = query.Where(s => s.ProjectId == projectId.Value);
        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);
        if (branchId.HasValue)
            query = query.Where(s => s.BranchId == branchId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.Code.ToLower().Contains(term)
                || s.Name.ToLower().Contains(term)
                || (s.NameAr != null && s.NameAr.ToLower().Contains(term))
                || (s.City != null && s.City.ToLower().Contains(term))
            );
        }
        return await query.OrderBy(s => s.Code).AsNoTracking().ToListAsync(ct);
    }

    public async Task<bool> HasBlockingReferencesAsync(Guid siteId, CancellationToken ct = default)
    {
        if (
            await db.ProjectStaffAssignments.AnyAsync(
                a => a.ConstructionSiteId == siteId && !a.IsDeleted,
                ct
            )
        )
            return true;
        if (
            await db.AttendanceRecords.AnyAsync(
                a => a.ConstructionSiteId == siteId && !a.IsDeleted,
                ct
            )
        )
            return true;
        return await db.DailyWageAttendanceEntries.AnyAsync(
            d => d.ConstructionSiteId == siteId && !d.IsDeleted,
            ct
        );
    }

    public async Task AddAsync(ConstructionSite site, CancellationToken ct = default) =>
        await db.ConstructionSites.AddAsync(site, ct);

    public Task UpdateAsync(ConstructionSite site, CancellationToken ct = default)
    {
        db.ConstructionSites.Update(site);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(ConstructionSite site, CancellationToken ct = default)
    {
        site.IsDeleted = true;
        db.ConstructionSites.Update(site);
        return Task.CompletedTask;
    }
}

public sealed class ProjectStaffAssignmentRepository(HrmsDbContext db)
    : IProjectStaffAssignmentRepository
{
    public Task<ProjectStaffAssignment?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.ProjectStaffAssignments
            .Include(a => a.Project)
            .Include(a => a.ConstructionSite)
            .Include(a => a.StaffMember)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, ct);

    public async Task<IReadOnlyList<ProjectStaffAssignment>> ListAsync(
        Guid? projectId = null,
        Guid? constructionSiteId = null,
        Guid? staffMemberId = null,
        bool? activeOnly = null,
        CancellationToken ct = default
    )
    {
        var query = db.ProjectStaffAssignments
            .Include(a => a.Project)
            .Include(a => a.ConstructionSite)
            .Include(a => a.StaffMember)
            .Where(a => !a.IsDeleted);
        if (projectId.HasValue)
            query = query.Where(a => a.ProjectId == projectId.Value);
        if (constructionSiteId.HasValue)
            query = query.Where(a => a.ConstructionSiteId == constructionSiteId.Value);
        if (staffMemberId.HasValue)
            query = query.Where(a => a.StaffMemberId == staffMemberId.Value);
        if (activeOnly == true)
            query = query.Where(a => a.IsActive);
        return await query
            .OrderByDescending(a => a.EffectiveFrom)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ProjectStaffAssignment>> GetOverlappingForStaffAsync(
        Guid staffMemberId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var end = effectiveTo ?? DateOnly.MaxValue;
        var query = db.ProjectStaffAssignments.Where(a =>
            a.StaffMemberId == staffMemberId
            && !a.IsDeleted
            && a.IsActive
            && a.EffectiveFrom <= end
            && (!a.EffectiveTo.HasValue || a.EffectiveTo.Value >= effectiveFrom)
        );
        if (excludeId.HasValue)
            query = query.Where(a => a.Id != excludeId.Value);
        return await query.AsNoTracking().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ProjectStaffAssignment>> GetActiveInPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    ) =>
        await db.ProjectStaffAssignments
            .Include(a => a.Project)
            .Include(a => a.ConstructionSite)
            .Where(a =>
                staffIds.Contains(a.StaffMemberId)
                && !a.IsDeleted
                && a.IsActive
                && a.EffectiveFrom <= endDate
                && (!a.EffectiveTo.HasValue || a.EffectiveTo.Value >= startDate)
            )
            .AsNoTracking()
            .ToListAsync(ct);

    public Task<ProjectStaffAssignment?> GetPrimaryActiveForStaffAsync(
        Guid staffMemberId,
        DateOnly onDate,
        CancellationToken ct = default
    ) =>
        db.ProjectStaffAssignments
            .Include(a => a.Project)
            .Include(a => a.ConstructionSite)
            .Where(a =>
                a.StaffMemberId == staffMemberId
                && !a.IsDeleted
                && a.IsActive
                && a.EffectiveFrom <= onDate
                && (!a.EffectiveTo.HasValue || a.EffectiveTo.Value >= onDate)
            )
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.AllocationPercentage)
            .FirstOrDefaultAsync(ct);

    public async Task AddAsync(ProjectStaffAssignment assignment, CancellationToken ct = default) =>
        await db.ProjectStaffAssignments.AddAsync(assignment, ct);

    public Task UpdateAsync(ProjectStaffAssignment assignment, CancellationToken ct = default)
    {
        db.ProjectStaffAssignments.Update(assignment);
        return Task.CompletedTask;
    }
}

public sealed class DailyWageAttendanceEntryRepository(HrmsDbContext db)
    : IDailyWageAttendanceEntryRepository
{
    public Task<DailyWageAttendanceEntry?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.DailyWageAttendanceEntries
            .Include(d => d.StaffMember)
            .Include(d => d.Project)
            .Include(d => d.ConstructionSite)
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);

    public Task<bool> ExistsForStaffDateProjectAsync(
        Guid staffMemberId,
        DateOnly workDate,
        Guid? projectId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = db.DailyWageAttendanceEntries.Where(d =>
            d.StaffMemberId == staffMemberId
            && d.WorkDate == workDate
            && d.ProjectId == projectId
            && !d.IsDeleted
            && d.Status != DailyWageEntryStatus.Rejected
        );
        if (excludeId.HasValue)
            query = query.Where(d => d.Id != excludeId.Value);
        return query.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<DailyWageAttendanceEntry>> ListAsync(
        Guid? staffMemberId = null,
        Guid? projectId = null,
        Guid? constructionSiteId = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        DailyWageEntryStatus? status = null,
        CancellationToken ct = default
    )
    {
        var query = db.DailyWageAttendanceEntries
            .Include(d => d.StaffMember)
            .Include(d => d.Project)
            .Include(d => d.ConstructionSite)
            .Where(d => !d.IsDeleted);
        if (staffMemberId.HasValue)
            query = query.Where(d => d.StaffMemberId == staffMemberId.Value);
        if (projectId.HasValue)
            query = query.Where(d => d.ProjectId == projectId.Value);
        if (constructionSiteId.HasValue)
            query = query.Where(d => d.ConstructionSiteId == constructionSiteId.Value);
        if (startDate.HasValue)
            query = query.Where(d => d.WorkDate >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(d => d.WorkDate <= endDate.Value);
        if (status.HasValue)
            query = query.Where(d => d.Status == status.Value);
        return await query
            .OrderByDescending(d => d.WorkDate)
            .ThenBy(d => d.StaffMember.EmployeeCode)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DailyWageAttendanceEntry>> GetApprovedForPayrollPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    ) =>
        await db.DailyWageAttendanceEntries
            .Include(d => d.Project)
            .Include(d => d.ConstructionSite)
            .Where(d =>
                staffIds.Contains(d.StaffMemberId)
                && d.WorkDate >= startDate
                && d.WorkDate <= endDate
                && !d.IsDeleted
                && d.Status == DailyWageEntryStatus.Approved
                && d.PayrollRunId == null
            )
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DailyWageAttendanceEntry>> GetByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    ) =>
        await db.DailyWageAttendanceEntries
            .Include(d => d.Project)
            .Include(d => d.ConstructionSite)
            .Where(d => d.PayrollRunId == payrollRunId && !d.IsDeleted)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task AddAsync(DailyWageAttendanceEntry entry, CancellationToken ct = default) =>
        await db.DailyWageAttendanceEntries.AddAsync(entry, ct);

    public async Task AddRangeAsync(
        IEnumerable<DailyWageAttendanceEntry> entries,
        CancellationToken ct = default
    ) => await db.DailyWageAttendanceEntries.AddRangeAsync(entries, ct);

    public Task UpdateAsync(DailyWageAttendanceEntry entry, CancellationToken ct = default)
    {
        db.DailyWageAttendanceEntries.Update(entry);
        return Task.CompletedTask;
    }
}

public sealed class ProjectLabourCostRepository(HrmsDbContext db) : IProjectLabourCostRepository
{
    public Task<ProjectLabourCostBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default) =>
        db.ProjectLabourCostBatches
            .Include(b => b.PayrollRun)
            .Include(b => b.PayrollPeriod)
            .Include(b => b.Lines.Where(l => !l.IsDeleted))
                .ThenInclude(l => l.StaffMember)
            .Include(b => b.Lines.Where(l => !l.IsDeleted))
                .ThenInclude(l => l.Project)
            .Include(b => b.Lines.Where(l => !l.IsDeleted))
                .ThenInclude(l => l.ConstructionSite)
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, ct);

    public Task<ProjectLabourCostBatch?> GetBatchByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    ) =>
        db.ProjectLabourCostBatches.FirstOrDefaultAsync(
            b => b.PayrollRunId == payrollRunId && !b.IsDeleted,
            ct
        );

    public async Task<IReadOnlyList<ProjectLabourCostBatch>> ListBatchesAsync(
        CancellationToken ct = default
    ) =>
        await db.ProjectLabourCostBatches
            .Include(b => b.PayrollRun)
            .Include(b => b.PayrollPeriod)
            .Where(b => !b.IsDeleted)
            .OrderByDescending(b => b.GeneratedAtUtc)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProjectLabourCostLine>> GetLinesByProjectAsync(
        Guid? projectId = null,
        Guid? payrollPeriodId = null,
        CancellationToken ct = default
    )
    {
        var query = db.ProjectLabourCostLines
            .Include(l => l.Batch)
            .Include(l => l.Project)
            .Include(l => l.ConstructionSite)
            .Include(l => l.StaffMember)
            .Where(l => !l.IsDeleted);
        if (projectId.HasValue)
            query = query.Where(l => l.ProjectId == projectId.Value);
        if (payrollPeriodId.HasValue)
            query = query.Where(l => l.Batch.PayrollPeriodId == payrollPeriodId.Value);
        return await query.AsNoTracking().ToListAsync(ct);
    }

    public async Task AddBatchAsync(ProjectLabourCostBatch batch, CancellationToken ct = default) =>
        await db.ProjectLabourCostBatches.AddAsync(batch, ct);

    public Task UpdateBatchAsync(ProjectLabourCostBatch batch, CancellationToken ct = default)
    {
        db.ProjectLabourCostBatches.Update(batch);
        return Task.CompletedTask;
    }
}
