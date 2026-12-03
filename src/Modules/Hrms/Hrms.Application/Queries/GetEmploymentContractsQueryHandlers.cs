using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetEmploymentContractsByStaffMemberQueryHandler
    : IRequestHandler<
        GetEmploymentContractsByStaffMemberQuery,
        Result<IReadOnlyList<EmploymentContractResponse>>
    >
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetEmploymentContractsByStaffMemberQueryHandler(
        IStaffMemberRepository staffRepository,
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _staffRepository = staffRepository;
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<EmploymentContractResponse>>> Handle(
        GetEmploymentContractsByStaffMemberQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffId is null || staffId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var contracts = await _contractRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("employment-contracts.view-salary");
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            null,
            canViewSalary ? Array.Empty<string>() : new[] { "basesalary" }
        );
        var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
        IOrderedEnumerable<EmploymentContract> orderedContracts = effectiveSortBy switch
        {
            "contractnumber" => descending
                ? contracts.OrderByDescending(
                    c => c.ContractNumber,
                    StringComparer.OrdinalIgnoreCase
                )
                : contracts.OrderBy(c => c.ContractNumber, StringComparer.OrdinalIgnoreCase),
            "contracttype" => descending
                ? contracts.OrderByDescending(c => c.ContractType)
                : contracts.OrderBy(c => c.ContractType),
            "status" => descending
                ? contracts.OrderByDescending(c => c.Status)
                : contracts.OrderBy(c => c.Status),
            "startdate" => descending
                ? contracts.OrderByDescending(c => c.StartDate)
                : contracts.OrderBy(c => c.StartDate),
            "enddate" => descending
                ? contracts.OrderByDescending(c => c.EndDate)
                : contracts.OrderBy(c => c.EndDate),
            "basesalary" => descending
                ? contracts.OrderByDescending(c => c.BaseSalary)
                : contracts.OrderBy(c => c.BaseSalary),
            "isactive" => descending
                ? contracts.OrderByDescending(c => c.IsActive)
                : contracts.OrderBy(c => c.IsActive),
            "createdat" => descending
                ? contracts.OrderByDescending(c => c.CreatedAt)
                : contracts.OrderBy(c => c.CreatedAt),
            _ => contracts.OrderByDescending(c => c.StartDate).ThenByDescending(c => c.CreatedAt),
        };

        var dtos = orderedContracts
            .ThenBy(c => c.Id)
            .Select(c =>
            {
                var res = c.ToResponse(_ids);
                return canViewSalary ? res : res with { BaseSalary = null };
            })
            .ToList();

        IReadOnlyList<EmploymentContractResponse> readonlyDtos = dtos;
        return Result.Success(readonlyDtos);
    }
}

public sealed class GetEmploymentContractByIdQueryHandler
    : IRequestHandler<GetEmploymentContractByIdQuery, Result<EmploymentContractResponse>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetEmploymentContractByIdQueryHandler(
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<EmploymentContractResponse>> Handle(
        GetEmploymentContractByIdQuery request,
        CancellationToken ct
    )
    {
        var contractId = _idEncryption.TryDecrypt(request.Id);
        if (contractId is null || contractId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid contract ID.");
        }

        var contract = await _contractRepository.GetByIdAsync(contractId.Value, ct);
        if (contract is null)
        {
            return Error.NotFound("ContractNotFound", "Employment contract not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (contract.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("employment-contracts.view-salary");
        var res = contract.ToResponse(_ids);

        return Result.Success(canViewSalary ? res : res with { BaseSalary = null });
    }
}

public sealed class GetExpiringContractsQueryHandler
    : IRequestHandler<GetExpiringContractsQuery, Result<IReadOnlyList<EmploymentContractResponse>>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetExpiringContractsQueryHandler(
        IEmploymentContractRepository contractRepository,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _contractRepository = contractRepository;
        _ids = ids;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<EmploymentContractResponse>>> Handle(
        GetExpiringContractsQuery request,
        CancellationToken ct
    )
    {
        var withinDays = Math.Clamp(request.WithinDays, 1, 365);
        var contracts = await _contractRepository.GetExpiringContractsAsync(
            _currentUser.TenantId,
            withinDays,
            ct
        );

        if (
            _staffRepository is not null
            && _scopeResolver is not null
            && !Services.HrmsBranchScopeHelper.IsTenantWideBypass(_currentUser)
            && !_currentUser.HasPermission(Services.HrmsBranchScopeHelper.BranchOverridePermission)
        )
        {
            var staffIds = contracts.Select(c => c.StaffMemberId).Distinct().ToList();
            var staffList =
                staffIds.Count > 0
                    ? await _staffRepository.GetByIdsAsync(staffIds, ct)
                    : Array.Empty<StaffMember>();
            var branchByStaff = staffList.ToDictionary(s => s.Id, s => s.HomeBranchId);
            var candidateBranches = branchByStaff
                .Values.Where(b => b.HasValue && b.Value != Guid.Empty)
                .Select(b => b!.Value);
            var allowedBranches =
                await Services.HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                    _scopeResolver,
                    _currentUser,
                    candidateBranches,
                    ct
                );
            if (allowedBranches is not null)
            {
                contracts = contracts
                    .Where(c =>
                        branchByStaff.TryGetValue(c.StaffMemberId, out var hb)
                        && hb.HasValue
                        && allowedBranches.Contains(hb.Value)
                    )
                    .ToList();
            }
        }

        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("employment-contracts.view-salary");
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            null,
            canViewSalary ? Array.Empty<string>() : new[] { "basesalary" }
        );
        var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
        IOrderedEnumerable<EmploymentContract> orderedContracts = effectiveSortBy switch
        {
            "contractnumber" => descending
                ? contracts.OrderByDescending(
                    c => c.ContractNumber,
                    StringComparer.OrdinalIgnoreCase
                )
                : contracts.OrderBy(c => c.ContractNumber, StringComparer.OrdinalIgnoreCase),
            "contracttype" => descending
                ? contracts.OrderByDescending(c => c.ContractType)
                : contracts.OrderBy(c => c.ContractType),
            "startdate" => descending
                ? contracts.OrderByDescending(c => c.StartDate)
                : contracts.OrderBy(c => c.StartDate),
            "enddate" => descending
                ? contracts.OrderByDescending(c => c.EndDate)
                : contracts.OrderBy(c => c.EndDate),
            "basesalary" => descending
                ? contracts.OrderByDescending(c => c.BaseSalary)
                : contracts.OrderBy(c => c.BaseSalary),
            "status" => descending
                ? contracts.OrderByDescending(c => c.Status)
                : contracts.OrderBy(c => c.Status),
            "createdat" => descending
                ? contracts.OrderByDescending(c => c.CreatedAt)
                : contracts.OrderBy(c => c.CreatedAt),
            _ => contracts.OrderBy(c => c.EndDate),
        };

        var dtos = orderedContracts
            .ThenBy(c => c.Id)
            .Select(c =>
            {
                var res = c.ToResponse(_ids);
                return canViewSalary ? res : res with { BaseSalary = null };
            })
            .ToList();

        IReadOnlyList<EmploymentContractResponse> readonlyDtos = dtos;
        return Result.Success(readonlyDtos);
    }
}
