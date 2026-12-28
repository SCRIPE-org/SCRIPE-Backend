using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Commands.Payroll;

public sealed class GenerateDraftPayrollRunCommandHandler
    : IRequestHandler<GenerateDraftPayrollRunCommand, Result<PayrollRunListResponse>>
{
    private readonly IPayrollPeriodRepository _periodRepository;
    private readonly IPayrollRunRepository _runRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IAttendanceRecordRepository _attendanceRepository;
    private readonly IGrossEarningsCalculator _grossCalculator;
    private readonly IEgyptianStatutoryCalculator _statutoryCalculator;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILogger<GenerateDraftPayrollRunCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IEmploymentContractRepository? _contractRepository;
    private readonly IDailyWageAttendanceEntryRepository? _dailyWageRepository;
    private readonly IEmployeeAdvanceRepository? _advanceRepository;
    private readonly IEmployeePenaltyRepository? _penaltyRepository;

    public GenerateDraftPayrollRunCommandHandler(
        IPayrollPeriodRepository periodRepository,
        IPayrollRunRepository runRepository,
        IStaffMemberRepository staffRepository,
        ICompensationRecordRepository compensationRepository,
        ICompensationComponentRepository componentRepository,
        IAttendanceRecordRepository attendanceRepository,
        IGrossEarningsCalculator grossCalculator,
        IEgyptianStatutoryCalculator statutoryCalculator,
        IStaffPersonalRecordRepository personalRecordRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILogger<GenerateDraftPayrollRunCommandHandler> logger,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IEmploymentContractRepository? contractRepository = null,
        IDailyWageAttendanceEntryRepository? dailyWageRepository = null,
        IEmployeeAdvanceRepository? advanceRepository = null,
        IEmployeePenaltyRepository? penaltyRepository = null
    )
    {
        _periodRepository = periodRepository;
        _runRepository = runRepository;
        _staffRepository = staffRepository;
        _compensationRepository = compensationRepository;
        _componentRepository = componentRepository;
        _attendanceRepository = attendanceRepository;
        _grossCalculator = grossCalculator;
        _statutoryCalculator = statutoryCalculator;
        _personalRecordRepository = personalRecordRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _contractRepository = contractRepository;
        _dailyWageRepository = dailyWageRepository;
        _advanceRepository = advanceRepository;
        _penaltyRepository = penaltyRepository;
    }

    public async Task<Result<PayrollRunListResponse>> Handle(
        GenerateDraftPayrollRunCommand command,
        CancellationToken ct
    )
    {
        var periodId = _idEncryption.TryDecrypt(command.Request.PayrollPeriodId);
        if (!periodId.HasValue)
        {
            return Error.Validation("InvalidPeriodId", "Invalid payroll period ID.");
        }

        var period = await _periodRepository.GetByIdAsync(periodId.Value, ct);
        if (period == null)
        {
            return Error.NotFound("PeriodNotFound", "Payroll period not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            period.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            period.TenantId,
            "Tenant-wide operational scope is required to generate draft payroll runs."
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        if (period.Status == PayrollPeriodStatus.Closed)
        {
            return Error.Conflict(
                "PeriodClosed",
                "Cannot generate a run for a closed payroll period."
            );
        }

        var existingDraft = await _runRepository.GetLatestDraftByPeriodIdAsync(period.Id, ct);
        if (existingDraft != null)
        {
            return Error.Conflict(
                "DraftExists",
                "A draft payroll run already exists for this period. Use recalculate to refresh it."
            );
        }

        var existingRuns = await _runRepository.ListRunsAsync(period.Id, ct);
        if (existingRuns != null && existingRuns.Any(r => r.Status == PayrollRunStatus.Finalized))
        {
            return Error.Conflict(
                "FinalizedRunExists",
                "A finalized payroll run already exists for this period. Finalized periods cannot generate duplicate payroll obligations."
            );
        }

        int runCount = await _runRepository.GetRunCountForPeriodAsync(period.Id, ct);
        string runNumber = $"PR-{period.Year}-{period.Month:D2}-{runCount + 1:D2}";
        var runId = Guid.NewGuid();

        var run = new Domain.Entities.PayrollRun
        {
            Id = runId,
            TenantId = period.TenantId,
            PayrollPeriodId = period.Id,
            RunNumber = runNumber,
            RunDate = DateTimeOffset.UtcNow,
            Status = PayrollRunStatus.Draft,
            Notes = command.Request.Notes?.Trim(),
        };

        var allStaff = await _staffRepository.GetAllAsync(ct);
        var eligibleStaff = allStaff
            .Where(s =>
                s.IsActive
                && DateOnly.FromDateTime(s.HireDate) <= period.EndDate
                && (
                    !s.EndDate.HasValue
                    || DateOnly.FromDateTime(s.EndDate.Value) >= period.StartDate
                )
            )
            .ToList();

        var staffIds = eligibleStaff.Select(s => s.Id).ToList();

        var rawCompRecords = await _compensationRepository.GetRatesForPeriodAsync(
            staffIds,
            period.StartDate,
            period.EndDate,
            ct
        );
        var compRecords = await ContractCompensationSyncHelper.MergeContractFallbacksAsync(
            _contractRepository,
            eligibleStaff,
            rawCompRecords,
            period.StartDate,
            period.EndDate,
            ct
        );
        var components = await _componentRepository.GetForPeriodAsync(
            staffIds,
            period.StartDate,
            period.EndDate,
            ct
        );
        var attendanceRecords = await _attendanceRepository.GetByDateRangeAsync(
            period.StartDate,
            period.EndDate,
            null,
            null,
            ct
        );

        var approvedDailyEntries = _dailyWageRepository is not null
            ? await _dailyWageRepository.GetApprovedForPayrollPeriodAsync(
                staffIds,
                period.StartDate,
                period.EndDate,
                ct
            )
            : [];
        var dueAdvanceRepayments = _advanceRepository is not null
            ? await _advanceRepository.GetDueRepaymentsForPeriodAsync(
                staffIds,
                period.Year,
                period.Month,
                ct
            )
            : [];
        var approvedPenalties = _penaltyRepository is not null
            ? await _penaltyRepository.GetApprovedForPayrollPeriodAsync(
                staffIds,
                period.Year,
                period.Month,
                ct
            )
            : [];

        decimal totalGross = 0;
        decimal totalNet = 0;
        int needsReviewCount = 0;

        foreach (var staff in eligibleStaff)
        {
            var calcResult = _grossCalculator.Calculate(
                staff,
                compRecords,
                components,
                attendanceRecords,
                period.StartDate,
                period.EndDate,
                runId
            );

            // Daily-wage integration: approved payable unit sheets supersede simple attendance count
            var staffDaily = approvedDailyEntries
                .Where(d => d.StaffMemberId == staff.Id)
                .ToList();
            if (staffDaily.Count > 0)
            {
                var sheetBase = staffDaily.Sum(d =>
                    Math.Round(d.PayableUnits * d.DailyRate, 2, MidpointRounding.AwayFromZero)
                );
                var sheetOt = staffDaily.Sum(d =>
                    Math.Round(d.OvertimeUnits * d.OvertimeRate, 2, MidpointRounding.AwayFromZero)
                );
                var oldBase = calcResult.EmployeeResult.BaseEarnings;
                var oldOt = calcResult.EmployeeResult.ApprovedOvertimeEarnings;
                calcResult.EmployeeResult.WageBasis = WageBasis.Daily;
                calcResult.EmployeeResult.BaseRate = staffDaily.Last().DailyRate;
                calcResult.EmployeeResult.BaseEarnings = sheetBase;
                calcResult.EmployeeResult.ApprovedOvertimeEarnings = sheetOt;
                calcResult.EmployeeResult.GrossEarnings =
                    calcResult.EmployeeResult.GrossEarnings - oldBase - oldOt + sheetBase + sheetOt;
                calcResult.EmployeeResult.LineItems.Add(
                    new Domain.Entities.PayrollLineItem
                    {
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = calcResult.EmployeeResult.Id,
                        LineType = PayrollLineType.BaseWage,
                        Description =
                            $"Approved Daily-Wage Sheet ({staffDaily.Sum(d => d.PayableUnits):0.##} units)",
                        Amount = sheetBase - oldBase,
                        CalculationDetails =
                            $"Reconciled to {staffDaily.Count} approved daily-wage entries totaling {sheetBase + sheetOt:0.00}.",
                    }
                );
                if (sheetOt - oldOt != 0m)
                {
                    calcResult.EmployeeResult.LineItems.Add(
                        new Domain.Entities.PayrollLineItem
                        {
                            TenantId = staff.TenantId,
                            PayrollEmployeeResultId = calcResult.EmployeeResult.Id,
                            LineType = PayrollLineType.Overtime,
                            Description =
                                $"Daily-Wage Overtime ({staffDaily.Sum(d => d.OvertimeUnits):0.##} hrs)",
                            Amount = sheetOt - oldOt,
                        }
                    );
                }
            }

            var personalRecord = await _personalRecordRepository.GetByStaffMemberIdAsync(
                staff.Id,
                ct
            );
            var staffComponents = components.Where(c => c.StaffMemberId == staff.Id).ToList();

            var statResult = _statutoryCalculator.Calculate(
                calcResult.EmployeeResult.GrossEarnings,
                calcResult.EmployeeResult.BaseRate,
                isSubjectToInsurance: staff.IsSubjectToSocialInsurance,
                period.StartDate,
                period.EndDate,
                staffComponents,
                personalRecord?.NationalId,
                wageBasis: calcResult.EmployeeResult.WageBasis
            );

            calcResult.EmployeeResult.EmployeeStatutoryWithholdings =
                statResult.TotalEmployeeStatutoryWithholdings;
            calcResult.EmployeeResult.EmployerStatutoryContributions =
                statResult.EmployerSocialInsurance;
            calcResult.EmployeeResult.InsurableWage = statResult.InsurableWage;
            calcResult.EmployeeResult.AnnualTaxableIncome = statResult.AnnualTaxableIncome;
            calcResult.EmployeeResult.EmployeeSocialInsuranceAmount =
                statResult.EmployeeSocialInsurance;
            calcResult.EmployeeResult.EmployerSocialInsuranceAmount =
                statResult.EmployerSocialInsurance;
            calcResult.EmployeeResult.IncomeTaxWithholdingAmount = statResult.MonthlyIncomeTax;
            calcResult.EmployeeResult.MartyrsFundAmount = statResult.MartyrsFund;

            // Authorized deductions from scheduled Employee Advance Repayments & Approved Penalties
            decimal opsDeductions = 0m;
            var empAdvRepayments = dueAdvanceRepayments
                .Where(r => r.Advance.StaffMemberId == staff.Id)
                .ToList();
            foreach (var rep in empAdvRepayments)
            {
                opsDeductions += rep.ScheduledAmount;
                calcResult.EmployeeResult.LineItems.Add(
                    new Domain.Entities.PayrollLineItem
                    {
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = calcResult.EmployeeResult.Id,
                        LineType = PayrollLineType.AuthorizedDeduction,
                        Description =
                            $"Advance Repayment {rep.Advance.AdvanceNumber} (#{rep.InstallmentNumber}/{rep.Advance.InstallmentCount})",
                        Amount = rep.ScheduledAmount,
                        IsPendingReview = false,
                    }
                );
            }

            var empPenalties = approvedPenalties
                .Where(p => p.StaffMemberId == staff.Id)
                .ToList();
            foreach (var pen in empPenalties)
            {
                opsDeductions += pen.Amount;
                calcResult.EmployeeResult.LineItems.Add(
                    new Domain.Entities.PayrollLineItem
                    {
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = calcResult.EmployeeResult.Id,
                        LineType = PayrollLineType.AuthorizedDeduction,
                        Description = $"Approved Penalty {pen.PenaltyNumber}: {pen.Reason}",
                        Amount = pen.Amount,
                        IsPendingReview = false,
                    }
                );
            }

            calcResult.EmployeeResult.RecordedDeductions += opsDeductions;
            var adjustedNet = Math.Max(0m, statResult.NetPayable - opsDeductions);
            calcResult.EmployeeResult.NetPayable = adjustedNet;

            if (statResult.RequiresReview)
            {
                calcResult.EmployeeResult.RequiresReview = true;
                calcResult.EmployeeResult.ReviewReason = string.IsNullOrEmpty(
                    calcResult.EmployeeResult.ReviewReason
                )
                    ? statResult.ReviewNotes
                    : $"{calcResult.EmployeeResult.ReviewReason}; {statResult.ReviewNotes}";
            }

            foreach (var statLine in statResult.StatutoryLines)
            {
                statLine.TenantId = staff.TenantId;
                statLine.PayrollEmployeeResultId = calcResult.EmployeeResult.Id;
                calcResult.EmployeeResult.LineItems.Add(statLine);
            }

            run.EmployeeResults.Add(calcResult.EmployeeResult);
            totalGross += calcResult.EmployeeResult.GrossEarnings;
            totalNet += adjustedNet;

            if (calcResult.EmployeeResult.RequiresReview)
            {
                needsReviewCount++;
            }
        }

        run.TotalGrossEarnings = totalGross;
        run.TotalNetPayable = totalNet;
        run.TotalEmployeesCount = eligibleStaff.Count;
        run.NeedsReviewCount = needsReviewCount;

        if (needsReviewCount > 0)
        {
            run.Status = PayrollRunStatus.NeedsReview;
        }

        await _runRepository.AddRunAsync(run, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Generated Draft Payroll Run {RunNumber} ({RunId}) for Period {PeriodId}. Gross: {TotalGross}, Net: {TotalNet}, Staff: {Count}, NeedsReview: {NeedsReview}",
            run.RunNumber,
            run.Id,
            period.Id,
            run.TotalGrossEarnings,
            run.TotalNetPayable,
            run.TotalEmployeesCount,
            run.NeedsReviewCount
        );

        var canViewSensitive =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var response = new PayrollRunListResponse(
            _idEncryption.Encrypt(run.Id),
            _idEncryption.Encrypt(period.Id),
            period.Name,
            period.Year,
            period.Month,
            run.RunNumber,
            run.RunDate,
            run.Status,
            canViewSensitive ? run.TotalGrossEarnings : null,
            canViewSensitive ? run.TotalNetPayable : null,
            run.TotalEmployeesCount,
            run.NeedsReviewCount,
            run.Notes,
            IsRedacted: !canViewSensitive
        );

        return Result<PayrollRunListResponse>.Success(response);
    }
}
