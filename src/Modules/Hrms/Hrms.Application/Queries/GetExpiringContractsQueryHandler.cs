using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Retrieves expiring employment contracts constrained by caller operational branch scope.
/// </summary>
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

        if (!await HrmsBranchScopeHelper.HasTenantWideScopeAsync(_scopeResolver, _currentUser, ct))
        {
            if (_staffRepository is null || _scopeResolver is null)
            {
                contracts = [];
            }
            else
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
                var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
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
