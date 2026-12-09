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

public sealed record GetCompensationComponentsSummaryQuery(
    string StaffMemberId,
    DateOnly? AsOfDate = null
) : IQuery<Result<CompensationComponentsSummaryResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCompensationComponentsSummaryQueryHandler
    : IRequestHandler<
        GetCompensationComponentsSummaryQuery,
        Result<CompensationComponentsSummaryResponse>
    >
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetCompensationComponentsSummaryQueryHandler(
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

    public async Task<Result<CompensationComponentsSummaryResponse>> Handle(
        GetCompensationComponentsSummaryQuery query,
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

        var targetDate = query.AsOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var activeComponents = await _componentRepository.GetActiveOnDateAsync(
            staff.Id,
            targetDate,
            ct
        );

        var canViewAmount =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation-components.view")
            || _currentUser.HasPermission("compensation.view");

        decimal totalAllowances = 0;
        decimal totalBonuses = 0;
        decimal totalCommissions = 0;
        decimal totalDeductions = 0;

        foreach (var c in activeComponents)
        {
            switch (c.Category)
            {
                case CompensationComponentCategory.Allowance:
                    totalAllowances += c.Amount;
                    break;
                case CompensationComponentCategory.Bonus:
                    totalBonuses += c.Amount;
                    break;
                case CompensationComponentCategory.Commission:
                    totalCommissions += c.Amount;
                    break;
                case CompensationComponentCategory.Deduction:
                    totalDeductions += c.Amount;
                    break;
            }
        }

        var dtos = activeComponents
            .Select(c =>
            {
                var res = c.ToResponse(_ids);
                return canViewAmount ? res : res with { Amount = null };
            })
            .ToList();

        var response = new CompensationComponentsSummaryResponse(
            StaffMemberId: _idEncryption.Encrypt(staff.Id),
            TotalAllowances: canViewAmount ? totalAllowances : null,
            TotalBonuses: canViewAmount ? totalBonuses : null,
            TotalCommissions: canViewAmount ? totalCommissions : null,
            TotalDeductions: canViewAmount ? totalDeductions : null,
            Currency: activeComponents.FirstOrDefault()?.Currency ?? "EGP",
            Items: dtos
        );

        return Result.Success(response);
    }
}
