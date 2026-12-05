using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetLeaveBalancesQuery(
    int Year,
    string? BranchId = null,
    string? DepartmentId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<LeaveBalanceListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetLeaveBalancesQueryHandler
    : IRequestHandler<GetLeaveBalancesQuery, Result<PagedResult<LeaveBalanceListResponse>>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetLeaveBalancesQueryHandler(
        ILeaveBalanceRepository balanceRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepository = balanceRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PagedResult<LeaveBalanceListResponse>>> Handle(
        GetLeaveBalancesQuery request,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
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
                    "Access to leave balances in this branch is not authorized."
                );
            }
        }

        Guid? deptId = null;
        if (!string.IsNullOrWhiteSpace(request.DepartmentId))
        {
            deptId = _idEncryption.TryDecrypt(request.DepartmentId);
            if (!deptId.HasValue || deptId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid department filter identifier."
                );
            }
        }

        var (shortCircuitEmpty, allowedBranchIds, postFilterFallback) = branchId.HasValue
            ? (false, null, false)
            : await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _balanceRepository.GetDistinctBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return new PagedResult<LeaveBalanceListResponse>(
                Array.Empty<LeaveBalanceListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var (items, totalCount) =
            (
                !string.IsNullOrWhiteSpace(request.SortBy)
                || !string.IsNullOrWhiteSpace(request.SortDirection)
            )
                ? await _balanceRepository.GetPagedSortedAsync(
                    request.Year,
                    branchId,
                    allowedBranchIds,
                    deptId,
                    request.Search,
                    request.Page,
                    request.PageSize,
                    request.SortBy,
                    request.SortDirection,
                    ct
                )
            : allowedBranchIds is not null
                ? await _balanceRepository.GetPagedByBranchesAsync(
                    request.Year,
                    allowedBranchIds,
                    deptId,
                    request.Search,
                    request.Page,
                    request.PageSize,
                    ct
                )
            : await _balanceRepository.GetPagedAsync(
                request.Year,
                branchId,
                deptId,
                request.Search,
                request.Page,
                request.PageSize,
                ct
            );

        var staffIds = items.Select(x => x.StaffMemberId).Distinct().ToList();
        var staffList = await _staffRepository.GetByIdsAsync(staffIds, ct);
        var staffDict = staffList.ToDictionary(s => s.Id);

        if (postFilterFallback && items.Count > 0)
        {
            var candidateBranches = staffDict
                .Values.Where(s => s.HomeBranchId.HasValue)
                .Select(s => s.HomeBranchId!.Value);
            var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowed is not null)
            {
                items = items
                    .Where(b =>
                        staffDict.TryGetValue(b.StaffMemberId, out var st)
                        && st.HomeBranchId.HasValue
                        && allowed.Contains(st.HomeBranchId.Value)
                    )
                    .ToList();
                totalCount = items.Count;
            }
        }

        var dtos = items
            .Select(b =>
            {
                staffDict.TryGetValue(b.StaffMemberId, out var staff);
                return new LeaveBalanceListResponse(
                    Id: _idEncryption.Encrypt(b.Id),
                    StaffMemberId: _idEncryption.Encrypt(b.StaffMemberId),
                    EmployeeCode: staff?.EmployeeCode ?? string.Empty,
                    StaffFullName: staff is not null
                        ? $"{staff.FirstName} {staff.LastName}".Trim()
                        : string.Empty,
                    DepartmentName: staff?.JobTitle,
                    BranchName: null,
                    LeaveYear: b.LeaveYear,
                    EntitledDays: b.EntitledDays,
                    OpeningBalanceDays: b.OpeningBalanceDays,
                    CarriedOverDays: b.CarriedOverDays,
                    AdjustedDays: b.AdjustedDays,
                    UsedDays: b.UsedDays,
                    RemainingDays: b.RemainingDays,
                    RequiresReview: b.RequiresReview
                );
            })
            .ToList();

        return new PagedResult<LeaveBalanceListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

public sealed record GetStaffLeaveBalanceQuery(string StaffMemberId, int Year)
    : IQuery<Result<LeaveBalanceResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetStaffLeaveBalanceQueryHandler
    : IRequestHandler<GetStaffLeaveBalanceQuery, Result<LeaveBalanceResponse>>
{
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffLeaveBalanceQueryHandler(
        ILeaveBalanceRepository balanceRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _balanceRepository = balanceRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveBalanceResponse>> Handle(
        GetStaffLeaveBalanceQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (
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
                "Access to staff member leave balance in this branch is not authorized."
            );
        }

        var balance = await _balanceRepository.GetByStaffAndYearAsync(
            staffId.Value,
            request.Year,
            ct
        );
        if (balance is null)
        {
            return Result.Success(
                new LeaveBalanceResponse(
                    Id: string.Empty,
                    StaffMemberId: _idEncryption.Encrypt(staff.Id),
                    EmployeeCode: staff.EmployeeCode,
                    StaffFullName: $"{staff.FirstName} {staff.LastName}".Trim(),
                    LeaveYear: request.Year,
                    EntitledDays: 0,
                    OpeningBalanceDays: 0,
                    CarriedOverDays: 0,
                    AdjustedDays: 0,
                    UsedDays: 0,
                    RemainingDays: 0,
                    PriorServiceYears: 0,
                    HasVerifiedDisability: false,
                    IsHazardousLocation: false,
                    CompanyPolicyDaysOverride: null,
                    EntitlementRuleApplied: null,
                    RequiresReview: true,
                    ReviewReason: "Balance record has not yet been calculated or initialized for this leave year.",
                    Notes: null,
                    UpdatedAt: DateTime.UtcNow
                )
            );
        }

        var res = balance.ToResponse(_ids);
        return Result.Success(
            res with
            {
                EmployeeCode = staff.EmployeeCode,
                StaffFullName = $"{staff.FirstName} {staff.LastName}".Trim(),
            }
        );
    }
}

public sealed record GetLeaveBalanceMovementsQuery(
    string StaffMemberId,
    int Year,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<LeaveBalanceMovementResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetLeaveBalanceMovementsQueryHandler
    : IRequestHandler<
        GetLeaveBalanceMovementsQuery,
        Result<IReadOnlyList<LeaveBalanceMovementResponse>>
    >
{
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetLeaveBalanceMovementsQueryHandler(
        ILeaveBalanceMovementRepository movementRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _movementRepository = movementRepository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<IReadOnlyList<LeaveBalanceMovementResponse>>> Handle(
        GetLeaveBalanceMovementsQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var movements = await _movementRepository.GetByStaffAndYearAsync(
            staffId.Value,
            request.Year,
            ct
        );
        var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
        IOrderedEnumerable<LeaveBalanceMovement> ordered = SortCriteriaHelper.NormalizeKey(
            request.SortBy
        ) switch
        {
            "createdat" => descending
                ? movements.OrderByDescending(m => m.CreatedAt)
                : movements.OrderBy(m => m.CreatedAt),
            "movementtype" => descending
                ? movements.OrderByDescending(m => m.MovementType)
                : movements.OrderBy(m => m.MovementType),
            "amountdays" => descending
                ? movements.OrderByDescending(m => m.AmountDays)
                : movements.OrderBy(m => m.AmountDays),
            "balanceafter" => descending
                ? movements.OrderByDescending(m => m.BalanceAfter)
                : movements.OrderBy(m => m.BalanceAfter),
            _ => movements.OrderByDescending(m => m.CreatedAt),
        };

        var dtos = ordered.ThenBy(m => m.Id).Select(m => m.ToResponse(_ids)).ToList();
        return Result.Success<IReadOnlyList<LeaveBalanceMovementResponse>>(dtos);
    }
}

public sealed record CalculateAnnualEntitlementPreviewQuery(
    string StaffMemberId,
    int Year,
    CalculateEntitlementRequest Request
) : IQuery<Result<AnnualLeaveCalculationPreviewResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class CalculateAnnualEntitlementPreviewQueryHandler
    : IRequestHandler<
        CalculateAnnualEntitlementPreviewQuery,
        Result<AnnualLeaveCalculationPreviewResponse>
    >
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly IEgyptAnnualLeaveCalculator _calculator;
    private readonly IIdEncryptionService _idEncryption;

    public CalculateAnnualEntitlementPreviewQueryHandler(
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        ILeaveBalanceRepository balanceRepository,
        IEgyptAnnualLeaveCalculator calculator,
        IIdEncryptionService idEncryption
    )
    {
        _staffRepository = staffRepository;
        _personalRecordRepository = personalRecordRepository;
        _balanceRepository = balanceRepository;
        _calculator = calculator;
        _idEncryption = idEncryption;
    }

    public async Task<Result<AnnualLeaveCalculationPreviewResponse>> Handle(
        CalculateAnnualEntitlementPreviewQuery query,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        var personalRecord = await _personalRecordRepository.GetByStaffMemberIdAsync(
            staffId.Value,
            ct
        );
        DateOnly? dob = null;
        if (personalRecord?.DateOfBirth.HasValue == true)
        {
            dob = DateOnly.FromDateTime(personalRecord.DateOfBirth.Value);
        }

        var hireDateOnly = DateOnly.FromDateTime(staff.HireDate);
        var existingBalance = await _balanceRepository.GetByStaffAndYearAsync(
            staffId.Value,
            query.Year,
            ct
        );

        var priorService = query.Request.PriorServiceYears
            ?? existingBalance?.PriorServiceYears
            ?? 0;
        var disability = query.Request.HasVerifiedDisability
            ?? existingBalance?.HasVerifiedDisability
            ?? false;
        var hazardous = query.Request.IsHazardousLocation
            ?? existingBalance?.IsHazardousLocation
            ?? false;
        var companyOverride = query.Request.CompanyPolicyDaysOverride
            ?? existingBalance?.CompanyPolicyDaysOverride;

        var calcInput = new AnnualLeaveCalculationInput(
            HireDate: hireDateOnly,
            DateOfBirth: dob,
            LeaveYear: query.Year,
            PriorServiceYears: priorService,
            HasVerifiedDisability: disability,
            IsHazardousLocation: hazardous,
            CompanyPolicyDaysOverride: companyOverride
        );

        var calcResult = _calculator.Calculate(calcInput);

        return Result.Success(
            new AnnualLeaveCalculationPreviewResponse(
                StaffMemberId: query.StaffMemberId,
                StaffFullName: $"{staff.FirstName} {staff.LastName}".Trim(),
                HireDate: hireDateOnly,
                DateOfBirth: dob,
                LeaveYear: query.Year,
                PriorServiceYears: priorService,
                HasVerifiedDisability: disability,
                IsHazardousLocation: hazardous,
                CompanyPolicyDaysOverride: companyOverride,
                StatutoryDays: calcResult.StatutoryDays,
                CalculatedEntitledDays: calcResult.EntitledDays,
                RuleApplied: calcResult.RuleApplied,
                RequiresReview: calcResult.RequiresReview,
                ReviewReason: calcResult.ReviewReason
            )
        );
    }
}
