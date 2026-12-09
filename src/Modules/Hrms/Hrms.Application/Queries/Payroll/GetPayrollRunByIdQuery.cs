using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollRunByIdQuery(string RunId)
    : IQuery<Result<PayrollRunDetailResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollRunByIdQueryHandler
    : IRequestHandler<GetPayrollRunByIdQuery, Result<PayrollRunDetailResponse>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetPayrollRunByIdQueryHandler(
        IPayrollRunRepository runRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _runRepository = runRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PayrollRunDetailResponse>> Handle(
        GetPayrollRunByIdQuery query,
        CancellationToken ct
    )
    {
        var runId = _idEncryption.TryDecrypt(query.RunId);
        if (!runId.HasValue)
        {
            return Error.Validation("InvalidRunId", "Invalid payroll run ID.");
        }

        var run = await _runRepository.GetByIdAsync(runId.Value, ct);
        if (run == null)
        {
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (run.TenantId != _currentUser.TenantId)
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
            !await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                run.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Tenant-wide operational scope is required to view payroll run details."
            );
        }

        bool canViewSensitive =
            _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var employees = run
            .EmployeeResults.OrderBy(e =>
                e.StaffMember != null
                    ? $"{e.StaffMember.FirstName} {e.StaffMember.LastName}"
                    : string.Empty
            )
            .Select(e => new PayrollEmployeeSummaryDto(
                _idEncryption.Encrypt(e.Id),
                _idEncryption.Encrypt(e.StaffMemberId),
                e.StaffMember?.EmployeeCode ?? string.Empty,
                e.StaffMember != null
                    ? $"{e.StaffMember.FirstName} {e.StaffMember.LastName}".Trim()
                    : string.Empty,
                e.StaffMember?.JobTitle,
                e.WageBasis,
                canViewSensitive ? e.BaseRate : null,
                canViewSensitive ? e.BaseEarnings : null,
                canViewSensitive ? e.RecurringAllowances : null,
                canViewSensitive ? e.OneOffEarnings : null,
                canViewSensitive ? e.ApprovedOvertimeEarnings : null,
                canViewSensitive ? e.RecordedDeductions : null,
                canViewSensitive ? e.GrossEarnings : null,
                canViewSensitive ? e.EmployeeStatutoryWithholdings : null,
                canViewSensitive ? e.EmployerStatutoryContributions : null,
                canViewSensitive ? e.NetPayable : null,
                e.RequiresReview,
                e.ReviewReason,
                IsRedacted: !canViewSensitive
            ))
            .ToList();

        var response = new PayrollRunDetailResponse(
            _idEncryption.Encrypt(run.Id),
            _idEncryption.Encrypt(run.PayrollPeriodId),
            run.PayrollPeriod?.Name ?? string.Empty,
            run.PayrollPeriod?.Year ?? 0,
            run.PayrollPeriod?.Month ?? 0,
            run.PayrollPeriod?.StartDate ?? DateOnly.MinValue,
            run.PayrollPeriod?.EndDate ?? DateOnly.MinValue,
            run.RunNumber,
            run.RunDate,
            run.Status,
            canViewSensitive ? run.TotalGrossEarnings : null,
            canViewSensitive ? run.TotalNetPayable : null,
            run.TotalEmployeesCount,
            run.NeedsReviewCount,
            run.Notes,
            IsRedacted: !canViewSensitive,
            employees,
            FinalizedAtUtc: run.FinalizedAtUtc,
            FinalizedBy: run.FinalizedBy,
            PaymentStatus: run.PaymentStatus,
            PaymentReference: run.PaymentReference,
            PaymentMethod: run.PaymentMethod,
            PaymentReportedAtUtc: run.PaymentReportedAtUtc
        );

        return Result.Success(response);
    }
}
