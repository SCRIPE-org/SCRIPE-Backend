using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Overview;

public sealed record GetHrmsOverviewQuery(DateOnly? AsOfDate = null, string? BranchId = null)
    : IQuery<Result<HrmsOverviewResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetHrmsOverviewQueryHandler
    : IRequestHandler<GetHrmsOverviewQuery, Result<HrmsOverviewResponse>>
{
    private readonly IHrmsOverviewRepository _overviewRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IBranchReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetHrmsOverviewQueryHandler(
        IHrmsOverviewRepository overviewRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDepartmentReader? departmentReader = null,
        IBranchReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _overviewRepo = overviewRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _departmentReader = departmentReader;
        _branchReader = branchReader;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<HrmsOverviewResponse>> Handle(
        GetHrmsOverviewQuery query,
        CancellationToken ct
    )
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrEmpty(query.BranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchGuid.HasValue)
            {
                return Error.Validation("InvalidBranchId", "Invalid branch identifier.");
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchGuid.Value,
                    ct
                )
            )
            {
                return Error.Forbidden("Access to HRMS overview in this branch is not authorized.");
            }
        }

        var asOfDate = query.AsOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        HrmsOverviewRawData raw;
        if (!branchGuid.HasValue)
        {
            var (shortCircuitEmpty, allowedBranchIds, _) =
                await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                    _scopeResolver,
                    _currentUser,
                    _overviewRepo.GetDistinctStaffBranchIdsAsync,
                    ct
                );

            raw =
                shortCircuitEmpty
                    ? new HrmsOverviewRawData(
                        new WorkforceOverviewCounts(0, 0, 0, 0, 0, new(), new()),
                        [],
                        0,
                        0,
                        [],
                        0,
                        new AttendanceOverviewCounts(
                            asOfDate,
                            0,
                            0,
                            0,
                            0,
                            0,
                            0,
                            false,
                            false,
                            null
                        ),
                        new CompensationOverviewCounts(0, 0, 0, 0, 0m, "EGP")
                    )
                : allowedBranchIds is not null
                    ? await _overviewRepo.GetOverviewDataByBranchesAsync(
                        asOfDate,
                        allowedBranchIds,
                        ct
                    )
                : await _overviewRepo.GetOverviewDataAsync(asOfDate, null, ct);
        }
        else
        {
            raw = await _overviewRepo.GetOverviewDataAsync(asOfDate, branchGuid, ct);
        }

        // ── 1. Workforce Pulse ────────────────────────────────────────────────
        var tenantId = _currentUser.TenantId;

        var branchDist = new List<DistributionItemDto>();
        foreach (var kvp in raw.Workforce.BranchCounts)
        {
            var label = "Main Branch";
            if (_branchReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                var branchRes = await _branchReader.GetByIdAsync(tenantId.Value, kvp.Key, ct);
                if (branchRes.IsSuccess && !string.IsNullOrWhiteSpace(branchRes.Value?.Name))
                {
                    label = branchRes.Value.Name;
                }
            }
            branchDist.Add(
                new DistributionItemDto(_idEncryption.Encrypt(kvp.Key), label, kvp.Value)
            );
        }

        var deptDist = new List<DistributionItemDto>();
        foreach (var kvp in raw.Workforce.DepartmentCounts)
        {
            var label = "General Department";
            string? labelAr = null;
            if (_departmentReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                var deptRes = await _departmentReader.GetByIdAsync(tenantId.Value, kvp.Key, ct);
                if (deptRes.IsSuccess && deptRes.Value != null)
                {
                    var resolved = !string.IsNullOrWhiteSpace(deptRes.Value.NameEn)
                        ? deptRes.Value.NameEn
                        : deptRes.Value.Name;
                    if (!string.IsNullOrWhiteSpace(resolved))
                    {
                        label = resolved;
                    }
                    if (!string.IsNullOrWhiteSpace(deptRes.Value.NameAr))
                    {
                        labelAr = deptRes.Value.NameAr;
                    }
                }
            }
            deptDist.Add(
                new DistributionItemDto(_idEncryption.Encrypt(kvp.Key), label, kvp.Value, labelAr)
            );
        }

        var workforce = new WorkforcePulseDto(
            raw.Workforce.TotalHeadcount,
            raw.Workforce.ActiveCount,
            raw.Workforce.ProbationCount,
            raw.Workforce.PendingStartCount,
            raw.Workforce.EndedCount,
            branchDist,
            deptDist
        );

        // ── 2. Attention Pulse ────────────────────────────────────────────────
        var expiringContracts = raw
            .ExpiringContracts.Select(c => new ExpiringContractSummaryDto(
                _idEncryption.Encrypt(c.StaffMemberId),
                c.StaffName,
                _idEncryption.Encrypt(c.ContractId),
                c.ContractNumber,
                c.ContractType,
                c.EndDate,
                c.DaysRemaining
            ))
            .ToList();

        var pendingLeaves = raw
            .PendingLeaves.Select(l => new PendingLeaveSummaryDto(
                _idEncryption.Encrypt(l.LeaveRequestId),
                _idEncryption.Encrypt(l.StaffMemberId),
                l.StaffName,
                l.LeaveTypeName,
                l.StartDate,
                l.EndDate,
                l.TotalDays
            ))
            .ToList();

        var attention = new AttentionPulseDto(
            raw.ContractsExpiring30DaysCount,
            raw.ContractsExpiring60DaysCount,
            expiringContracts,
            raw.PendingLeaves.Count,
            pendingLeaves,
            raw.UnassignedCompensationCount
        );

        // ── 3. Attendance Snapshot ────────────────────────────────────────────
        var attendance = new AttendanceSnapshotDto(
            raw.Attendance.AsOfDate,
            raw.Attendance.ScheduledCount,
            raw.Attendance.PresentCount,
            raw.Attendance.LateCount,
            raw.Attendance.IncompletePunchesCount,
            raw.Attendance.ConfirmedAbsentCount,
            raw.Attendance.ApprovedLeaveCount,
            raw.Attendance.HasRecordedData,
            raw.Attendance.IsNonWorkingDay,
            raw.Attendance.NonWorkingDayReason
        );

        // ── 4. Compensation Overview (Strictly Permission-Guarded) ─────────────
        bool canViewComp = _currentUser.HasPermission("compensation.view");

        CompensationOverviewDto compensation;
        if (canViewComp)
        {
            compensation = new CompensationOverviewDto(
                false,
                raw.Compensation.MonthlyHeadcount,
                raw.Compensation.DailyHeadcount,
                raw.Compensation.HourlyHeadcount,
                raw.Compensation.UnassignedHeadcount,
                raw.Compensation.TotalMonthlyComparableBaseRate,
                raw.Compensation.Currency
            );
        }
        else
        {
            compensation = new CompensationOverviewDto(
                true,
                null,
                null,
                null,
                null,
                null,
                raw.Compensation.Currency
            );
        }

        return Result<HrmsOverviewResponse>.Success(
            new HrmsOverviewResponse(workforce, attention, attendance, compensation)
        );
    }
}
