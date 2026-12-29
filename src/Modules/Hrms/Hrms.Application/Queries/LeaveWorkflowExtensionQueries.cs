using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

// ── 1. Calculate Schedule-Aware Working Days Preview ──

public record CalculateLeaveWorkingDaysQuery(
    string StaffMemberId,
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null
) : IQuery<Result<ScheduleAwareLeaveCalculationResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class CalculateLeaveWorkingDaysQueryHandler
    : IRequestHandler<CalculateLeaveWorkingDaysQuery, Result<ScheduleAwareLeaveCalculationResult>>
{
    private readonly IScheduleAwareLeaveCalculator _calculator;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CalculateLeaveWorkingDaysQueryHandler(
        IScheduleAwareLeaveCalculator calculator,
        IStaffMemberRepository staffRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _calculator = calculator;
        _staffRepo = staffRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<ScheduleAwareLeaveCalculationResult>> Handle(
        CalculateLeaveWorkingDaysQuery query,
        CancellationToken ct
    )
    {
        Guid? staffId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffId.HasValue || staffId.Value == Guid.Empty)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member identifier.");
        }

        var staff = await _staffRepo.GetByIdAsync(staffId.Value, ct);
        if (staff == null || staff.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Staff member not found.");
        }

        if (
            (_currentUser.TenantId.HasValue && staff.TenantId != _currentUser.TenantId.Value)
            || (!_currentUser.TenantId.HasValue && !_currentUser.IsSuperAdmin)
        )
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                "Cross-tenant access is forbidden."
            );
        }

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(query.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to leave calculation in this branch is not authorized."
                );
            }
        }
        else if (
            staff.HomeBranchId.HasValue
            && !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId.Value,
                ct
            )
        )
        {
            return Error.Forbidden(
                "Access to staff member leave calculation in this branch is not authorized."
            );
        }

        var result = await _calculator.CalculateChargeableDaysAsync(
            staffId.Value,
            query.StartDate,
            query.EndDate,
            branchId ?? staff.HomeBranchId,
            ct
        );

        return Result<ScheduleAwareLeaveCalculationResult>.Success(result);
    }
}

// ── 2. Leave Balances Summary Report ──

public record GetLeaveBalancesSummaryReportQuery(
    int LeaveYear,
    string? BranchId = null,
    string? DepartmentId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<LeaveBalancesSummaryReportResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetLeaveBalancesSummaryReportQueryHandler
    : IRequestHandler<
        GetLeaveBalancesSummaryReportQuery,
        Result<LeaveBalancesSummaryReportResponse>
    >
{
    private readonly ILeaveBalanceRepository _balanceRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetLeaveBalancesSummaryReportQueryHandler(
        ILeaveBalanceRepository balanceRepo,
        IStaffMemberRepository staffRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepo = balanceRepo;
        _staffRepo = staffRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveBalancesSummaryReportResponse>> Handle(
        GetLeaveBalancesSummaryReportQuery query,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(query.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to leave balances report in this branch is not authorized."
                );
            }
        }

        Guid? departmentId = null;
        if (!string.IsNullOrWhiteSpace(query.DepartmentId))
        {
            departmentId = _idEncryption.TryDecrypt(query.DepartmentId);
            if (!departmentId.HasValue || departmentId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid department filter identifier."
                );
            }
        }

        var balances = await _balanceRepo.GetAllForYearAsync(
            query.LeaveYear,
            branchId,
            departmentId,
            ct
        );
        var staffIds = balances.Select(b => b.StaffMemberId).Distinct().ToList();
        var staffDict = (await _staffRepo.GetByIdsAsync(staffIds, ct)).ToDictionary(s => s.Id);

        if (!branchId.HasValue)
        {
            var candidateBranches = staffDict
                .Values.Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
                .Select(s => s.HomeBranchId!.Value);
            var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowedBranches is not null)
            {
                balances = balances
                    .Where(b =>
                        staffDict.TryGetValue(b.StaffMemberId, out var st)
                        && st.HomeBranchId.HasValue
                        && allowedBranches.Contains(st.HomeBranchId.Value)
                    )
                    .ToList();
            }
        }

        var items = new List<LeaveBalanceReportItemDto>();

        foreach (var b in balances)
        {
            staffDict.TryGetValue(b.StaffMemberId, out var staff);
            var fullName =
                staff != null
                    ? $"{staff.FirstName} {staff.LastName}".Trim()
                    : _idEncryption.Encrypt(b.StaffMemberId);
            var employeeCode = staff?.EmployeeCode ?? "—";
            string? branchName = null;
            string? departmentName = null;

            decimal totalPool = b.EntitledDays + b.CarriedOverDays + b.AdjustedDays;
            decimal utilPercent =
                totalPool > 0 ? Math.Round((b.UsedDays / totalPool) * 100m, 1) : 0m;

            items.Add(
                new LeaveBalanceReportItemDto(
                    StaffMemberId: _idEncryption.Encrypt(b.StaffMemberId),
                    EmployeeCode: employeeCode,
                    StaffFullName: fullName,
                    BranchName: branchName,
                    DepartmentName: departmentName,
                    EntitledDays: b.EntitledDays,
                    CarriedOverDays: b.CarriedOverDays,
                    AdjustedDays: b.AdjustedDays,
                    UsedDays: b.UsedDays,
                    RemainingDays: b.RemainingDays,
                    UtilizationPercentage: utilPercent,
                    RequiresReview: b.RequiresReview
                )
            );
        }

        decimal totalEntitled = items.Sum(i => i.EntitledDays);
        decimal totalCarriedOver = items.Sum(i => i.CarriedOverDays);
        decimal totalAdjusted = items.Sum(i => i.AdjustedDays);
        decimal totalUsed = items.Sum(i => i.UsedDays);
        decimal totalRemaining = items.Sum(i => i.RemainingDays);

        decimal aggregatePool = totalEntitled + totalCarriedOver + totalAdjusted;
        decimal avgUtil =
            aggregatePool > 0 ? Math.Round((totalUsed / aggregatePool) * 100m, 1) : 0m;

        int lowBalanceCount = items.Count(i => i.RemainingDays <= 3m && i.RemainingDays >= 0m);
        int negativeBalanceCount = items.Count(i => i.RemainingDays < 0m);
        int needsReviewCount = items.Count(i => i.RequiresReview);

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<LeaveBalanceReportItemDto> orderedItems =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "employeecode" => descending
                    ? items.OrderByDescending(i => i.EmployeeCode, StringComparer.OrdinalIgnoreCase)
                    : items.OrderBy(i => i.EmployeeCode, StringComparer.OrdinalIgnoreCase),
                "stafffullname" => descending
                    ? items.OrderByDescending(
                        i => i.StaffFullName,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : items.OrderBy(i => i.StaffFullName, StringComparer.OrdinalIgnoreCase),
                "entitleddays" => descending
                    ? items.OrderByDescending(i => i.EntitledDays)
                    : items.OrderBy(i => i.EntitledDays),
                "carriedoverdays" => descending
                    ? items.OrderByDescending(i => i.CarriedOverDays)
                    : items.OrderBy(i => i.CarriedOverDays),
                "adjusteddays" => descending
                    ? items.OrderByDescending(i => i.AdjustedDays)
                    : items.OrderBy(i => i.AdjustedDays),
                "useddays" => descending
                    ? items.OrderByDescending(i => i.UsedDays)
                    : items.OrderBy(i => i.UsedDays),
                "remainingdays" => descending
                    ? items.OrderByDescending(i => i.RemainingDays)
                    : items.OrderBy(i => i.RemainingDays),
                "utilizationpercentage" => descending
                    ? items.OrderByDescending(i => i.UtilizationPercentage)
                    : items.OrderBy(i => i.UtilizationPercentage),
                "requiresreview" => descending
                    ? items.OrderByDescending(i => i.RequiresReview)
                    : items.OrderBy(i => i.RequiresReview),
                _ => items.OrderBy(i => i.StaffFullName, StringComparer.OrdinalIgnoreCase),
            };
        var sortedItems = orderedItems
            .ThenBy(i => i.StaffMemberId, StringComparer.Ordinal)
            .ToList();

        var report = new LeaveBalancesSummaryReportResponse(
            LeaveYear: query.LeaveYear,
            TotalEmployees: items.Count,
            TotalEntitledDays: totalEntitled,
            TotalCarriedOverDays: totalCarriedOver,
            TotalAdjustedDays: totalAdjusted,
            TotalUsedDays: totalUsed,
            TotalRemainingDays: totalRemaining,
            AverageUtilizationPercentage: avgUtil,
            LowBalanceCount: lowBalanceCount,
            NegativeBalanceCount: negativeBalanceCount,
            NeedsReviewCount: needsReviewCount,
            Items: sortedItems
        );

        return Result<LeaveBalancesSummaryReportResponse>.Success(report);
    }
}

// ── 3. Upcoming Approved Leaves Calendar Query ──

public record GetUpcomingApprovedLeavesQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<List<UpcomingApprovedLeaveDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetUpcomingApprovedLeavesQueryHandler
    : IRequestHandler<GetUpcomingApprovedLeavesQuery, Result<List<UpcomingApprovedLeaveDto>>>
{
    private readonly ILeaveRequestRepository _requestRepo;
    private readonly ILeaveTypeRepository _leaveTypeRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetUpcomingApprovedLeavesQueryHandler(
        ILeaveRequestRepository requestRepo,
        ILeaveTypeRepository leaveTypeRepo,
        IStaffMemberRepository staffRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _requestRepo = requestRepo;
        _leaveTypeRepo = leaveTypeRepo;
        _staffRepo = staffRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<List<UpcomingApprovedLeaveDto>>> Handle(
        GetUpcomingApprovedLeavesQuery query,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var fromDate = query.FromDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var toDate = query.ToDate ?? fromDate.AddDays(60);

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(query.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to upcoming leaves in this branch is not authorized."
                );
            }
        }

        Guid? departmentId = null;
        if (!string.IsNullOrWhiteSpace(query.DepartmentId))
        {
            departmentId = _idEncryption.TryDecrypt(query.DepartmentId);
            if (!departmentId.HasValue || departmentId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid department filter identifier."
                );
            }
        }

        var requests = await _requestRepo.GetUpcomingApprovedLeavesAsync(
            tenantId,
            fromDate,
            toDate,
            branchId,
            departmentId,
            ct
        );

        var staffIds = requests.Select(r => r.StaffMemberId).Distinct().ToList();
        var staffDict = (await _staffRepo.GetByIdsAsync(staffIds, ct)).ToDictionary(s => s.Id);

        if (!branchId.HasValue)
        {
            var candidateBranches = staffDict
                .Values.Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
                .Select(s => s.HomeBranchId!.Value);
            var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowedBranches is not null)
            {
                requests = requests
                    .Where(r =>
                        staffDict.TryGetValue(r.StaffMemberId, out var st)
                        && st.HomeBranchId.HasValue
                        && allowedBranches.Contains(st.HomeBranchId.Value)
                    )
                    .ToList();
            }
        }

        var leaveTypes = await _leaveTypeRepo.GetAllAsync(ct);
        var typeDict = leaveTypes.ToDictionary(t => t.Id);

        var dtos = requests
            .Select(r =>
            {
                staffDict.TryGetValue(r.StaffMemberId, out var staff);
                typeDict.TryGetValue(r.LeaveTypeId, out var lt);

                return new UpcomingApprovedLeaveDto(
                    LeaveRequestId: _idEncryption.Encrypt(r.Id),
                    StaffMemberId: _idEncryption.Encrypt(r.StaffMemberId),
                    EmployeeCode: staff?.EmployeeCode ?? "—",
                    StaffFullName: staff != null
                        ? $"{staff.FirstName} {staff.LastName}".Trim()
                        : "—",
                    BranchName: null,
                    DepartmentName: null,
                    LeaveTypeCode: lt?.Code ?? "—",
                    LeaveTypeName: lt?.NameEn ?? "—",
                    StartDate: r.StartDate,
                    EndDate: r.EndDate,
                    TotalDays: r.TotalDays,
                    Reason: r.Reason,
                    LeaveTypeNameAr: lt?.NameAr
                );
            })
            .ToList();

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<UpcomingApprovedLeaveDto> ordered = SortCriteriaHelper.NormalizeKey(
            query.SortBy
        ) switch
        {
            "startdate" => descending
                ? dtos.OrderByDescending(d => d.StartDate)
                : dtos.OrderBy(d => d.StartDate),
            "enddate" => descending
                ? dtos.OrderByDescending(d => d.EndDate)
                : dtos.OrderBy(d => d.EndDate),
            "totaldays" => descending
                ? dtos.OrderByDescending(d => d.TotalDays)
                : dtos.OrderBy(d => d.TotalDays),
            "employeecode" => descending
                ? dtos.OrderByDescending(d => d.EmployeeCode, StringComparer.OrdinalIgnoreCase)
                : dtos.OrderBy(d => d.EmployeeCode, StringComparer.OrdinalIgnoreCase),
            "stafffullname" => descending
                ? dtos.OrderByDescending(d => d.StaffFullName, StringComparer.OrdinalIgnoreCase)
                : dtos.OrderBy(d => d.StaffFullName, StringComparer.OrdinalIgnoreCase),
            "leavetypecode" => descending
                ? dtos.OrderByDescending(d => d.LeaveTypeCode, StringComparer.OrdinalIgnoreCase)
                : dtos.OrderBy(d => d.LeaveTypeCode, StringComparer.OrdinalIgnoreCase),
            _ => dtos.OrderBy(d => d.StartDate),
        };

        return Result<List<UpcomingApprovedLeaveDto>>.Success(
            ordered.ThenBy(d => d.LeaveRequestId, StringComparer.Ordinal).ToList()
        );
    }
}
