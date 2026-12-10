using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Compensation;

public sealed record GetStaffCompensationComponentsQuery(
    string StaffMemberId,
    CompensationComponentCategory? Category = null,
    bool ActiveOnly = false,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<CompensationComponentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetStaffCompensationComponentsQueryHandler
    : IRequestHandler<
        GetStaffCompensationComponentsQuery,
        Result<IReadOnlyList<CompensationComponentResponse>>
    >
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffCompensationComponentsQueryHandler(
        ICompensationComponentRepository componentRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _componentRepository = componentRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<CompensationComponentResponse>>> Handle(
        GetStaffCompensationComponentsQuery query,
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

        var components = await _componentRepository.GetByStaffMemberIdAsync(
            staff.Id,
            query.Category,
            query.ActiveOnly,
            ct
        );

        var canViewAmount =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation-components.view")
            || _currentUser.HasPermission("compensation.view");

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            query.SortBy,
            null,
            canViewAmount ? Array.Empty<string>() : new[] { "amount" }
        );
        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.CompensationComponent> ordered = effectiveSortBy switch
        {
            "title" => descending
                ? components.OrderByDescending(c => c.Title, StringComparer.OrdinalIgnoreCase)
                : components.OrderBy(c => c.Title, StringComparer.OrdinalIgnoreCase),
            "code" => descending
                ? components.OrderByDescending(c => c.Code, StringComparer.OrdinalIgnoreCase)
                : components.OrderBy(c => c.Code, StringComparer.OrdinalIgnoreCase),
            "category" => descending
                ? components.OrderByDescending(c => c.Category)
                : components.OrderBy(c => c.Category),
            "frequency" => descending
                ? components.OrderByDescending(c => c.Frequency)
                : components.OrderBy(c => c.Frequency),
            "amount" => descending
                ? components.OrderByDescending(c => c.Amount)
                : components.OrderBy(c => c.Amount),
            "effectivefrom" => descending
                ? components.OrderByDescending(c => c.EffectiveFrom)
                : components.OrderBy(c => c.EffectiveFrom),
            "effectiveto" => descending
                ? components.OrderByDescending(c => c.EffectiveTo)
                : components.OrderBy(c => c.EffectiveTo),
            "status" => descending
                ? components.OrderByDescending(c => c.Status)
                : components.OrderBy(c => c.Status),
            "createdat" => descending
                ? components.OrderByDescending(c => c.CreatedAt)
                : components.OrderBy(c => c.CreatedAt),
            _ => components
                .OrderByDescending(c => c.EffectiveFrom)
                .ThenByDescending(c => c.CreatedAt),
        };

        var dtos = ordered
            .ThenBy(c => c.Id)
            .Select(c =>
            {
                var res = c.ToResponse(_ids);
                return canViewAmount ? res : res with { Amount = null };
            })
            .ToList();

        IReadOnlyList<CompensationComponentResponse> result = dtos;
        return Result.Success(result);
    }
}
