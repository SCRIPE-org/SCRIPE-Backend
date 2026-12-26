using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetEmployeePayslipQuery(string PayrollRunId, string EmployeeResultId)
    : IQuery<Result<EmployeePayslipResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEmployeePayslipQueryHandler
    : IRequestHandler<GetEmployeePayslipQuery, Result<EmployeePayslipResponse>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IStaffReader? _staffReader;

    public GetEmployeePayslipQueryHandler(
        IPayrollRunRepository runRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffMemberRepository? staffRepository = null,
        IStaffReader? staffReader = null
    )
    {
        _runRepository = runRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
        _staffRepository = staffRepository;
        _staffReader = staffReader;
    }

    public async Task<Result<EmployeePayslipResponse>> Handle(
        GetEmployeePayslipQuery query,
        CancellationToken ct
    )
    {
        var resultId = _idEncryption.TryDecrypt(query.EmployeeResultId);
        if (!resultId.HasValue)
        {
            return Error.Validation("InvalidEmployeeResultId", "Invalid employee result ID.");
        }

        var result = await _runRepository.GetEmployeeResultByIdAsync(resultId.Value, ct);
        if (result == null)
        {
            return Error.NotFound("ResultNotFound", "Employee payroll result not found.");
        }

        var entityTenantId =
            result.TenantId ?? result.PayrollRun?.TenantId ?? result.StaffMember?.TenantId;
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

        // Authorization check: User can view if they have payroll.view + sensitive viewing rights,
        // OR if this payslip belongs to the authenticated user.
        var staff =
            result.StaffMember
            ?? (
                result.StaffMemberId != Guid.Empty && _staffRepository is not null
                    ? await _staffRepository.GetByIdAsync(result.StaffMemberId, ct)
                    : null
            );

        bool hasHrmsPayrollPermission =
            _currentUser.HasPermission("payroll.view")
            && (
                _currentUser.HasPermission("payroll.view-sensitive")
                || _currentUser.HasPermission("compensation.view")
            );

        var isSelf = false;
        if (
            staff is not null
            && entityTenantId.HasValue
            && HrmsBranchScopeHelper.CanUseSelfService(_currentUser)
            && _currentUser.Id is { } actorUserId
            && _staffReader is not null
        )
        {
            isSelf =
                await _staffReader.GetActiveStaffIdForUserAsync(
                    entityTenantId.Value,
                    actorUserId,
                    ct
                ) == staff.Id;
        }

        if (!hasHrmsPayrollPermission && !isSelf)
        {
            return Error.Forbidden(
                "PayslipForbidden",
                "You do not have permission to access this employee payslip."
            );
        }

        if (
            !isSelf
            && !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff?.HomeBranchId,
                ct,
                entityTenantId
            )
        )
        {
            return Error.Forbidden(
                "PayslipForbidden",
                "Access to this employee payslip's branch is not authorized."
            );
        }

        var lineItems = result
            .LineItems.OrderBy(l => l.LineType)
            .ThenBy(l => l.Description)
            .Select(l => new PayrollLineItemDto(
                _idEncryption.Encrypt(l.Id),
                l.LineType,
                l.Description,
                l.Amount,
                l.CalculationDetails,
                l.IsPendingReview,
                IsRedacted: false
            ))
            .ToList();

        var empSocialInsurance = lineItems
            .Where(l => l.LineType == PayrollLineType.EmployeeSocialInsurance)
            .Sum(l => l.Amount ?? 0);

        var incomeTax = lineItems
            .Where(l => l.LineType == PayrollLineType.IncomeTaxWithholding)
            .Sum(l => l.Amount ?? 0);

        var martyrsFund = lineItems
            .Where(l => l.LineType == PayrollLineType.MartyrsFund)
            .Sum(l => l.Amount ?? 0);

        var authorizedDeductions = lineItems
            .Where(l => l.LineType == PayrollLineType.AuthorizedDeduction)
            .Sum(l => l.Amount ?? 0);

        var employerSocialInsurance = lineItems
            .Where(l => l.LineType == PayrollLineType.EmployerSocialInsurance)
            .Sum(l => l.Amount ?? 0);

        var period = result.PayrollRun?.PayrollPeriod;
        var run = result.PayrollRun;

        var payslip = new EmployeePayslipResponse(
            _idEncryption.Encrypt(result.Id),
            _idEncryption.Encrypt(result.PayrollRunId),
            run?.RunNumber ?? string.Empty,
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
            result.BaseRate,
            result.BaseEarnings,
            result.RecurringAllowances,
            result.OneOffEarnings,
            result.ApprovedOvertimeEarnings,
            result.GrossEarnings,
            empSocialInsurance,
            incomeTax,
            martyrsFund,
            authorizedDeductions,
            result.EmployeeStatutoryWithholdings,
            result.NetPayable,
            employerSocialInsurance,
            run?.Status ?? PayrollRunStatus.Draft,
            run?.FinalizedAtUtc,
            run?.PaymentStatus ?? PayrollPaymentStatus.NotReported,
            run?.PaymentReference,
            run?.PaymentMethod,
            DateTimeOffset.UtcNow,
            lineItems
        );

        return Result.Success(payslip);
    }
}
