using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetEmployeePayrollBreakdownQuery(string EmployeeResultId)
    : IQuery<Result<PayrollEmployeeDetailResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEmployeePayrollBreakdownQueryHandler
    : IRequestHandler<GetEmployeePayrollBreakdownQuery, Result<PayrollEmployeeDetailResponse>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IStaffMemberRepository? _staffRepository;

    public GetEmployeePayrollBreakdownQueryHandler(
        IPayrollRunRepository runRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffMemberRepository? staffRepository = null
    )
    {
        _runRepository = runRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
        _staffRepository = staffRepository;
    }

    public async Task<Result<PayrollEmployeeDetailResponse>> Handle(
        GetEmployeePayrollBreakdownQuery query,
        CancellationToken ct
    )
    {
        var resultId = _idEncryption.TryDecrypt(query.EmployeeResultId);
        if (!resultId.HasValue)
        {
            return Error.Validation(
                "InvalidEmployeeResultId",
                "Invalid employee payroll result ID."
            );
        }

        var result = await _runRepository.GetEmployeeResultByIdAsync(resultId.Value, ct);
        if (result == null)
        {
            return Error.NotFound("ResultNotFound", "Employee payroll result not found.");
        }

        var entityTenantId = result.TenantId
            ?? result.PayrollRun?.TenantId
            ?? result.StaffMember?.TenantId;
        if (_currentUser.TenantId.HasValue)
        {
            if (entityTenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var staff = result.StaffMember
            ?? (
                result.StaffMemberId != Guid.Empty && _staffRepository is not null
                    ? await _staffRepository.GetByIdAsync(result.StaffMemberId, ct)
                    : null
            );

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff?.HomeBranchId,
                ct,
                entityTenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Access to this employee's payroll breakdown is not authorized."
            );
        }

        bool canViewSensitive =
            _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var lineItems = result
            .LineItems.OrderBy(l => l.LineType)
            .ThenBy(l => l.Description)
            .Select(l => new PayrollLineItemDto(
                _idEncryption.Encrypt(l.Id),
                l.LineType,
                l.Description,
                canViewSensitive ? l.Amount : null,
                l.CalculationDetails,
                l.IsPendingReview,
                IsRedacted: !canViewSensitive
            ))
            .ToList();

        var period = result.PayrollRun?.PayrollPeriod;

        var response = new PayrollEmployeeDetailResponse(
            _idEncryption.Encrypt(result.Id),
            _idEncryption.Encrypt(result.PayrollRunId),
            result.PayrollRun?.RunNumber ?? string.Empty,
            period?.Name ?? string.Empty,
            period?.StartDate ?? DateOnly.MinValue,
            period?.EndDate ?? DateOnly.MinValue,
            _idEncryption.Encrypt(result.StaffMemberId),
            result.StaffMember?.EmployeeCode ?? string.Empty,
            result.StaffMember != null
                ? $"{result.StaffMember.FirstName} {result.StaffMember.LastName}".Trim()
                : string.Empty,
            result.StaffMember?.JobTitle,
            null,
            result.WageBasis,
            canViewSensitive ? result.BaseRate : null,
            canViewSensitive ? result.BaseEarnings : null,
            canViewSensitive ? result.RecurringAllowances : null,
            canViewSensitive ? result.OneOffEarnings : null,
            canViewSensitive ? result.ApprovedOvertimeEarnings : null,
            canViewSensitive ? result.RecordedDeductions : null,
            canViewSensitive ? result.GrossEarnings : null,
            canViewSensitive ? result.EmployeeStatutoryWithholdings : null,
            canViewSensitive ? result.EmployerStatutoryContributions : null,
            canViewSensitive ? result.NetPayable : null,
            result.RequiresReview,
            result.ReviewReason,
            IsRedacted: !canViewSensitive,
            lineItems
        );

        return Result.Success(response);
    }
}
