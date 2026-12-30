using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Payroll;

public sealed record RecordPayrollPaymentReferenceCommand(
    string PayrollRunId,
    RecordPayrollPaymentReferenceRequest Request
) : ICommand<PayrollRunDetailResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RecordPayrollPaymentReferenceCommandHandler
    : IRequestHandler<RecordPayrollPaymentReferenceCommand, Result<PayrollRunDetailResponse>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public RecordPayrollPaymentReferenceCommandHandler(
        IPayrollRunRepository runRepository,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _runRepository = runRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PayrollRunDetailResponse>> Handle(
        RecordPayrollPaymentReferenceCommand command,
        CancellationToken ct
    )
    {
        var runId = _idEncryption.TryDecrypt(command.PayrollRunId);
        if (!runId.HasValue)
        {
            return Error.Validation("InvalidPayrollRunId", "Invalid payroll run ID.");
        }

        var run = await _runRepository.GetByIdAsync(runId.Value, ct);
        if (run == null)
        {
            return Error.NotFound("PayrollRunNotFound", "Payroll run not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                run.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperUser || _currentUser.IsPersonalAccessToken)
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
                "Tenant-wide operational scope is required to record payroll payment references."
            );
        }

        if (run.Status != PayrollRunStatus.Finalized)
        {
            return Error.Validation(
                "RunNotFinalized",
                "Payment reference can only be recorded against finalized payroll runs."
            );
        }

        if (run.PaymentStatus == PayrollPaymentStatus.Reconciled)
        {
            return Error.Conflict(
                "PayrollAlreadyReconciled",
                "Payroll run payment has already been reconciled by Finance and cannot be modified."
            );
        }

        if (string.IsNullOrWhiteSpace(command.Request.ReferenceNumber))
        {
            return Error.Validation(
                "EmptyReferenceNumber",
                "Payment reference number cannot be empty."
            );
        }

        if (string.IsNullOrWhiteSpace(command.Request.PaymentMethod))
        {
            return Error.Validation(
                "EmptyPaymentMethod",
                "Payment method cannot be empty."
            );
        }

        var trimmedRef = command.Request.ReferenceNumber.Trim();
        var trimmedMethod = command.Request.PaymentMethod.Trim();
        var trimmedNote = command.Request.Notes?.Trim();
        var noteEntry = string.IsNullOrWhiteSpace(trimmedNote) ? null : $"Payment: {trimmedNote}";
        var isDuplicateRetry =
            run.PaymentStatus == PayrollPaymentStatus.PaymentReported
            && string.Equals(run.PaymentReference, trimmedRef, StringComparison.Ordinal)
            && string.Equals(run.PaymentMethod, trimmedMethod, StringComparison.Ordinal)
            && (
                noteEntry is null
                || (run.Notes?.Contains(noteEntry, StringComparison.Ordinal) == true)
            );

        if (!isDuplicateRetry)
        {
            // Stamped as Unverified / PaymentReported until reconciled by Finance
            run.PaymentStatus = PayrollPaymentStatus.PaymentReported;
            run.PaymentReference = trimmedRef;
            run.PaymentMethod = trimmedMethod;
            run.PaymentReportedAtUtc = DateTimeOffset.UtcNow;
            run.PaymentReportedBy = _currentUser.Username
                ?? _currentUser.Id?.ToString()
                ?? "Authorized Operator";

            if (
                noteEntry is not null
                && run.Notes?.Contains(noteEntry, StringComparison.Ordinal) != true
            )
            {
                run.Notes = string.IsNullOrWhiteSpace(run.Notes)
                    ? noteEntry
                    : $"{run.Notes} | {noteEntry}";
            }

            await _runRepository.UpdateRunAsync(run, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        bool canViewSensitive =
            _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var employees = await _runRepository.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        var period = run.PayrollPeriod;

        var employeeSummaries = employees
            .Select(e => new PayrollEmployeeSummaryDto(
                _idEncryption.Encrypt(e.Id),
                _idEncryption.Encrypt(e.StaffMemberId),
                e.StaffMember?.EmployeeCode ?? string.Empty,
                e.StaffMember != null
                    ? $"{e.StaffMember.FirstName} {e.StaffMember.LastName}".Trim()
                    : string.Empty,
                null,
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
            period?.Name ?? string.Empty,
            period?.Year ?? run.RunDate.Year,
            period?.Month ?? run.RunDate.Month,
            period?.StartDate ?? DateOnly.MinValue,
            period?.EndDate ?? DateOnly.MinValue,
            run.RunNumber,
            run.RunDate,
            run.Status,
            canViewSensitive ? run.TotalGrossEarnings : null,
            canViewSensitive ? run.TotalNetPayable : null,
            run.TotalEmployeesCount,
            run.NeedsReviewCount,
            run.Notes,
            IsRedacted: !canViewSensitive,
            employeeSummaries,
            run.FinalizedAtUtc,
            run.FinalizedBy,
            run.PaymentStatus,
            run.PaymentReference,
            run.PaymentMethod,
            run.PaymentReportedAtUtc
        );

        return Result.Success(response);
    }
}
