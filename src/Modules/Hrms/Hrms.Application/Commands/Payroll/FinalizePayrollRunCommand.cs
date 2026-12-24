using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Payroll;

public sealed record FinalizePayrollRunCommand(
    string PayrollRunId,
    FinalizePayrollRunRequest Request
) : ICommand<PayrollRunDetailResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class FinalizePayrollRunCommandHandler
    : IRequestHandler<FinalizePayrollRunCommand, Result<PayrollRunDetailResponse>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IDailyWageAttendanceEntryRepository? _dailyWageRepository;
    private readonly IEmployeeAdvanceRepository? _advanceRepository;
    private readonly IEmployeePenaltyRepository? _penaltyRepository;

    public FinalizePayrollRunCommandHandler(
        IPayrollRunRepository runRepository,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IDailyWageAttendanceEntryRepository? dailyWageRepository = null,
        IEmployeeAdvanceRepository? advanceRepository = null,
        IEmployeePenaltyRepository? penaltyRepository = null
    )
    {
        _runRepository = runRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
        _dailyWageRepository = dailyWageRepository;
        _advanceRepository = advanceRepository;
        _penaltyRepository = penaltyRepository;
    }

    public async Task<Result<PayrollRunDetailResponse>> Handle(
        FinalizePayrollRunCommand command,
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
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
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
                "Tenant-wide operational scope is required to finalize payroll runs."
            );
        }

        if (run.Status == PayrollRunStatus.Finalized)
        {
            return Error.Conflict(
                "RunAlreadyFinalized",
                "Payroll run is already finalized and sealed."
            );
        }

        // Finalization checks
        if (run.NeedsReviewCount > 0 && !command.Request.ForceOverrideReviewAlerts)
        {
            return Error.Validation(
                "UnresolvedReviewAlerts",
                $"Cannot finalize payroll run with {run.NeedsReviewCount} unresolved review alerts. Resolve review flags or supply explicit authorization override."
            );
        }

        // Seal run immutably
        run.Status = PayrollRunStatus.Finalized;
        run.FinalizedAtUtc = DateTimeOffset.UtcNow;
        run.FinalizedBy = _currentUser.Username
            ?? _currentUser.Id?.ToString()
            ?? "Authorized Operator";

        if (!string.IsNullOrWhiteSpace(command.Request.Notes))
        {
            run.Notes = string.IsNullOrWhiteSpace(run.Notes)
                ? command.Request.Notes
                : $"{run.Notes} | Finalization: {command.Request.Notes}";
        }

        await _runRepository.UpdateRunAsync(run, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        bool canViewSensitive =
            _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var employees = await _runRepository.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        var period = run.PayrollPeriod;

        if (_dailyWageRepository is not null && period is not null)
        {
            var empIds = employees.Select(e => e.StaffMemberId).Distinct().ToList();
            var dueDaily = await _dailyWageRepository.GetApprovedForPayrollPeriodAsync(
                empIds,
                period.StartDate,
                period.EndDate,
                ct
            );
            foreach (var entry in dueDaily)
            {
                entry.Status = DailyWageEntryStatus.PaidInPayroll;
                entry.PayrollRunId = run.Id;
                await _dailyWageRepository.UpdateAsync(entry, ct);
            }
            if (dueDaily.Count > 0)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        if (period is not null && (_advanceRepository is not null || _penaltyRepository is not null))
        {
            var empIds = employees.Select(e => e.StaffMemberId).Distinct().ToList();
            bool dirty = false;

            if (_advanceRepository is not null)
            {
                var repayments = await _advanceRepository.GetDueRepaymentsForPeriodAsync(
                    empIds,
                    period.Year,
                    period.Month,
                    ct
                );
                foreach (var rep in repayments)
                {
                    rep.Status = AdvanceRepaymentStatus.DeductedInPayroll;
                    rep.PaidAmount = rep.ScheduledAmount;
                    rep.PayrollRunId = run.Id;
                    rep.PaidAtUtc = DateTimeOffset.UtcNow;
                    rep.Reference = run.RunNumber;
                    rep.Advance.RepaidAmount += rep.ScheduledAmount;
                    rep.Advance.RemainingBalance = Math.Max(
                        0m,
                        rep.Advance.PrincipalAmount - rep.Advance.RepaidAmount
                    );
                    rep.Advance.Status = rep.Advance.RemainingBalance <= 0m
                        ? EmployeeAdvanceStatus.Settled
                        : EmployeeAdvanceStatus.Repaying;
                    await _advanceRepository.UpdateRepaymentAsync(rep, ct);
                    await _advanceRepository.UpdateAsync(rep.Advance, ct);
                    dirty = true;
                }
            }

            if (_penaltyRepository is not null)
            {
                var penalties = await _penaltyRepository.GetApprovedForPayrollPeriodAsync(
                    empIds,
                    period.Year,
                    period.Month,
                    ct
                );
                foreach (var pen in penalties)
                {
                    pen.Status = EmployeePenaltyStatus.AppliedInPayroll;
                    pen.PayrollRunId = run.Id;
                    await _penaltyRepository.UpdateAsync(pen, ct);
                    dirty = true;
                }
            }

            if (dirty)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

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
