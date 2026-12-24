using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.ProjectCosts;

public sealed record GenerateProjectLabourCostAllocationCommand(
    GenerateProjectLabourCostRequest Request
) : ICommand<ProjectLabourCostBatchDetailDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Allocates a finalized payroll run's authoritative labour cost (Gross + Employer SI) across projects
/// with penny-exact reconciliation using priority: DailyWageEntries -> AttendanceBySite ->
/// ProjectAssignmentSplit -> Unallocated.
/// </summary>
public sealed class GenerateProjectLabourCostAllocationCommandHandler(
    IProjectLabourCostRepository costRepo,
    IPayrollRunRepository runRepo,
    IDailyWageAttendanceEntryRepository dailyWageRepo,
    IAttendanceRecordRepository attendanceRepo,
    IProjectStaffAssignmentRepository assignmentRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GenerateProjectLabourCostAllocationCommand, Result<ProjectLabourCostBatchDetailDto>>
{
    public async Task<Result<ProjectLabourCostBatchDetailDto>> Handle(
        GenerateProjectLabourCostAllocationCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;

        var runId = enc.TryDecrypt(command.Request.PayrollRunId);
        if (!runId.HasValue)
            return Error.Validation("InvalidPayrollRunId", "Invalid payroll run ID.");

        var run = await runRepo.GetByIdAsync(runId.Value, ct);
        if (run is null || run.TenantId != tenantId)
            return Error.NotFound("PayrollRunNotFound", "Payroll run not found.");
        if (run.Status != PayrollRunStatus.Finalized)
            return Error.Conflict(
                "RunNotFinalized",
                "Labour cost allocation requires a finalized payroll run."
            );

        if (await costRepo.GetBatchByPayrollRunIdAsync(run.Id, ct) is not null)
            return Error.Conflict(
                "AllocationBatchExists",
                "A project labour cost allocation batch already exists for this payroll run."
            );

        var period = run.PayrollPeriod;
        var empResults = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        var staffIds = empResults.Select(e => e.StaffMemberId).Distinct().ToList();

        var dailyEntries = await dailyWageRepo.GetByPayrollRunIdAsync(run.Id, ct);
        var attendance = period is not null
            ? await attendanceRepo.GetByDateRangeAsync(period.StartDate, period.EndDate, null, null, ct)
            : [];
        var assignments = period is not null
            ? await assignmentRepo.GetActiveInPeriodAsync(staffIds, period.StartDate, period.EndDate, ct)
            : [];

        var batchId = Guid.NewGuid();
        var lines = new List<ProjectLabourCostLine>();
        decimal totalCost = 0m;
        decimal totalAllocated = 0m;
        decimal totalUnallocated = 0m;

        foreach (var emp in empResults)
        {
            var empGross = emp.GrossEarnings;
            var empEmployerSi = emp.EmployerStatutoryContributions;
            var empTotal = empGross + empEmployerSi;
            totalCost += empTotal;

            if (empTotal == 0m)
                continue;

            var empDaily = dailyEntries
                .Where(d => d.StaffMemberId == emp.StaffMemberId && d.ProjectId.HasValue)
                .ToList();

            var buckets = new List<(Guid? ProjectId, Guid? SiteId, LabourAllocationBasis Basis, decimal Weight, decimal Units)>();

            if (empDaily.Count > 0)
            {
                foreach (var grp in empDaily.GroupBy(d => new { d.ProjectId, d.ConstructionSiteId }))
                {
                    buckets.Add((
                        grp.Key.ProjectId,
                        grp.Key.ConstructionSiteId,
                        LabourAllocationBasis.DailyWageEntries,
                        grp.Sum(d => d.TotalAmount),
                        grp.Sum(d => d.PayableUnits)
                    ));
                }
            }
            else
            {
                var empAtt = attendance
                    .Where(a =>
                        a.StaffMemberId == emp.StaffMemberId
                        && a.ProjectId.HasValue
                        && a.Status is AttendanceStatus.Present or AttendanceStatus.Incomplete or AttendanceStatus.NeedsReview
                    )
                    .ToList();

                if (empAtt.Count > 0)
                {
                    foreach (var grp in empAtt.GroupBy(a => new { a.ProjectId, a.ConstructionSiteId }))
                    {
                        var count = (decimal)grp.Count();
                        buckets.Add((
                            grp.Key.ProjectId,
                            grp.Key.ConstructionSiteId,
                            LabourAllocationBasis.AttendanceBySite,
                            count,
                            count
                        ));
                    }
                }
                else
                {
                    var empAssign = assignments
                        .Where(a => a.StaffMemberId == emp.StaffMemberId)
                        .ToList();
                    if (empAssign.Count > 0)
                    {
                        var assignWeightSum = empAssign.Sum(a => a.AllocationPercentage);
                        foreach (var a in empAssign)
                        {
                            buckets.Add((
                                a.ProjectId,
                                a.ConstructionSiteId,
                                LabourAllocationBasis.ProjectAssignmentSplit,
                                a.AllocationPercentage,
                                0m
                            ));
                        }
                        if (assignWeightSum < 100m)
                        {
                            buckets.Add((
                                null,
                                null,
                                LabourAllocationBasis.Unallocated,
                                100m - assignWeightSum,
                                0m
                            ));
                        }
                    }
                    else
                    {
                        buckets.Add((null, null, LabourAllocationBasis.Unallocated, 1m, 0m));
                    }
                }
            }

            var totalWeight = buckets.Sum(b => b.Weight);
            if (totalWeight <= 0m)
            {
                buckets = [(null, null, LabourAllocationBasis.Unallocated, 1m, 0m)];
                totalWeight = 1m;
            }

            decimal grossRemaining = empGross;
            decimal siRemaining = empEmployerSi;
            for (int i = 0; i < buckets.Count; i++)
            {
                var b = buckets[i];
                var isLast = i == buckets.Count - 1;
                var ratio = Math.Round(b.Weight / totalWeight, 6, MidpointRounding.AwayFromZero);
                var allocGross = isLast
                    ? grossRemaining
                    : Math.Round(empGross * b.Weight / totalWeight, 2, MidpointRounding.AwayFromZero);
                var allocSi = isLast
                    ? siRemaining
                    : Math.Round(empEmployerSi * b.Weight / totalWeight, 2, MidpointRounding.AwayFromZero);
                grossRemaining -= allocGross;
                siRemaining -= allocSi;
                var allocTotal = allocGross + allocSi;

                if (b.ProjectId.HasValue)
                    totalAllocated += allocTotal;
                else
                    totalUnallocated += allocTotal;

                lines.Add(new ProjectLabourCostLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    BatchId = batchId,
                    PayrollRunId = run.Id,
                    PayrollEmployeeResultId = emp.Id,
                    StaffMemberId = emp.StaffMemberId,
                    ProjectId = b.ProjectId,
                    ConstructionSiteId = b.SiteId,
                    AllocationBasis = b.Basis,
                    AllocationRatio = ratio,
                    WorkDaysOrUnits = b.Units,
                    GrossWageAmount = allocGross,
                    EmployerSocialInsuranceAmount = allocSi,
                    TotalAllocatedAmount = allocTotal,
                });
            }
        }

        var batch = new ProjectLabourCostBatch
        {
            Id = batchId,
            TenantId = tenantId,
            PayrollRunId = run.Id,
            PayrollPeriodId = run.PayrollPeriodId,
            Status = LabourCostAllocationStatus.Draft,
            TotalPayrollCost = totalCost,
            TotalAllocatedCost = totalAllocated,
            TotalUnallocatedCost = totalUnallocated,
            Currency = "EGP",
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            GeneratedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized",
            Notes = command.Request.Notes?.Trim(),
            Lines = lines,
        };

        await costRepo.AddBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);

        var loaded = await costRepo.GetBatchByIdAsync(batch.Id, ct) ?? batch;
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return ProjectCostDtoMapper.ToDetail(loaded, enc, canView);
    }
}

public sealed record FinalizeProjectLabourCostBatchCommand(
    string Id,
    FinalizeProjectLabourCostRequest Request
) : ICommand<ProjectLabourCostBatchDetailDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class FinalizeProjectLabourCostBatchCommandHandler(
    IProjectLabourCostRepository costRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<FinalizeProjectLabourCostBatchCommand, Result<ProjectLabourCostBatchDetailDto>>
{
    public async Task<Result<ProjectLabourCostBatchDetailDto>> Handle(
        FinalizeProjectLabourCostBatchCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidBatchId", "Invalid allocation batch ID.");
        var batch = await costRepo.GetBatchByIdAsync(id.Value, ct);
        if (batch is null || batch.TenantId != currentUser.TenantId)
            return Error.NotFound("BatchNotFound", "Allocation batch not found.");
        if (batch.Status == LabourCostAllocationStatus.Finalized)
            return Error.Conflict("BatchAlreadyFinalized", "Allocation batch is already finalized.");

        batch.Status = LabourCostAllocationStatus.Finalized;
        batch.FinalizedAtUtc = DateTimeOffset.UtcNow;
        batch.FinalizedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized";
        if (!string.IsNullOrWhiteSpace(command.Request.Notes))
            batch.Notes = command.Request.Notes.Trim();

        await costRepo.UpdateBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return ProjectCostDtoMapper.ToDetail(batch, enc, canView);
    }
}

internal static class ProjectCostDtoMapper
{
    public static ProjectLabourCostBatchDto ToDto(
        ProjectLabourCostBatch b,
        IIdEncryptionService enc,
        bool canView
    ) =>
        new(
            enc.Encrypt(b.Id),
            enc.Encrypt(b.PayrollRunId),
            b.PayrollRun?.RunNumber ?? string.Empty,
            enc.Encrypt(b.PayrollPeriodId),
            b.PayrollPeriod?.Name ?? string.Empty,
            b.PayrollPeriod?.Year ?? 0,
            b.PayrollPeriod?.Month ?? 0,
            b.Status,
            canView ? b.TotalPayrollCost : null,
            canView ? b.TotalAllocatedCost : null,
            canView ? b.TotalUnallocatedCost : null,
            b.TotalPayrollCost - (b.TotalAllocatedCost + b.TotalUnallocatedCost),
            b.Currency,
            b.GeneratedAtUtc,
            b.GeneratedBy,
            b.FinalizedAtUtc,
            b.FinalizedBy,
            b.Notes,
            !canView
        );

    public static ProjectLabourCostBatchDetailDto ToDetail(
        ProjectLabourCostBatch b,
        IIdEncryptionService enc,
        bool canView
    )
    {
        var lines = b.Lines
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.Project?.Code ?? "ZZZ-UNALLOCATED")
            .ThenBy(l => l.StaffMember?.EmployeeCode)
            .Select(l => new ProjectLabourCostLineDto(
                enc.Encrypt(l.Id),
                enc.Encrypt(l.StaffMemberId),
                l.StaffMember?.EmployeeCode ?? string.Empty,
                l.StaffMember?.DisplayName ?? string.Empty,
                l.ProjectId.HasValue ? enc.Encrypt(l.ProjectId.Value) : null,
                l.Project?.Code,
                l.Project?.Name,
                l.ConstructionSiteId.HasValue ? enc.Encrypt(l.ConstructionSiteId.Value) : null,
                l.ConstructionSite?.Name,
                l.AllocationBasis,
                l.AllocationRatio,
                l.WorkDaysOrUnits,
                canView ? l.GrossWageAmount : null,
                canView ? l.EmployerSocialInsuranceAmount : null,
                canView ? l.TotalAllocatedAmount : null,
                l.Notes
            ))
            .ToList();

        var totalCost = b.TotalPayrollCost;
        var breakdown = b.Lines
            .Where(l => !l.IsDeleted)
            .GroupBy(l => new { l.ProjectId, Code = l.Project?.Code ?? "UNALLOCATED", Name = l.Project?.Name ?? "Unallocated Overhead" })
            .Select(g =>
            {
                var gTotal = g.Sum(x => x.TotalAllocatedAmount);
                return new ProjectCostBreakdownRowDto(
                    g.Key.ProjectId.HasValue ? enc.Encrypt(g.Key.ProjectId.Value) : null,
                    g.Key.Code,
                    g.Key.Name,
                    !g.Key.ProjectId.HasValue,
                    g.Select(x => x.StaffMemberId).Distinct().Count(),
                    g.Sum(x => x.WorkDaysOrUnits),
                    canView ? g.Sum(x => x.GrossWageAmount) : null,
                    canView ? g.Sum(x => x.EmployerSocialInsuranceAmount) : null,
                    canView ? gTotal : null,
                    totalCost > 0 ? Math.Round(gTotal / totalCost * 100m, 2) : 0m
                );
            })
            .OrderBy(r => r.IsUnallocated)
            .ThenByDescending(r => r.TotalCost ?? 0m)
            .ToList();

        return new ProjectLabourCostBatchDetailDto(ToDto(b, enc, canView), lines, breakdown);
    }
}
