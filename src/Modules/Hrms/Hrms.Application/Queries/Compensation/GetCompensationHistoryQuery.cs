using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Compensation;

public sealed record GetCompensationHistoryQuery(
    string StaffMemberId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<CompensationRecordResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCompensationHistoryQueryHandler
    : IRequestHandler<
        GetCompensationHistoryQuery,
        Result<IReadOnlyList<CompensationRecordResponse>>
    >
{
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetCompensationHistoryQueryHandler(
        ICompensationRecordRepository compensationRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _compensationRepository = compensationRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<CompensationRecordResponse>>> Handle(
        GetCompensationHistoryQuery query,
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

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Access to this staff member's branch is not authorized."
            );
        }

        var records = await _compensationRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation.view")
            || _currentUser.HasPermission("employment-contracts.view-salary");

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            query.SortBy,
            null,
            canViewSalary ? Array.Empty<string>() : new[] { "baserate" }
        );
        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);

        var responses = records
            .Select(r =>
            {
                var dto = r.ToResponse(_ids);
                return canViewSalary ? dto : dto with { BaseRate = null };
            })
            .ToList();

        IOrderedEnumerable<CompensationRecordResponse> ordered = effectiveSortBy switch
        {
            "effectivefrom" => descending
                ? responses.OrderByDescending(r => r.EffectiveFrom)
                : responses.OrderBy(r => r.EffectiveFrom),
            "effectiveto" => descending
                ? responses.OrderByDescending(r => r.EffectiveTo)
                : responses.OrderBy(r => r.EffectiveTo),
            "wagebasis" => descending
                ? responses.OrderByDescending(r => r.WageBasis)
                : responses.OrderBy(r => r.WageBasis),
            "baserate" => descending
                ? responses.OrderByDescending(r => r.BaseRate)
                : responses.OrderBy(r => r.BaseRate),
            "isactive" => descending
                ? responses.OrderByDescending(r => r.IsActive)
                : responses.OrderBy(r => r.IsActive),
            "createdat" => descending
                ? responses.OrderByDescending(r => r.CreatedAt)
                : responses.OrderBy(r => r.CreatedAt),
            _ => responses
                .OrderByDescending(r => r.EffectiveFrom)
                .ThenByDescending(r => r.CreatedAt),
        };

        IReadOnlyList<CompensationRecordResponse> result = ordered
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .ToList();
        return Result.Success(result);
    }
}
