using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Commands.Payroll;

public sealed class RecalculateDraftPayrollRunCommandHandler
    : IRequestHandler<RecalculateDraftPayrollRunCommand, Result<PayrollRunListResponse>>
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
    private readonly ILogger<RecalculateDraftPayrollRunCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IEmploymentContractRepository? _contractRepository;

    public RecalculateDraftPayrollRunCommandHandler(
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
        ILogger<RecalculateDraftPayrollRunCommandHandler> logger,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IEmploymentContractRepository? contractRepository = null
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
    }

    public async Task<Result<PayrollRunListResponse>> Handle(
        RecalculateDraftPayrollRunCommand command,
        CancellationToken ct
    )
    {
        var runId = _idEncryption.TryDecrypt(command.RunId);
        if (!runId.HasValue)
        {
            return Error.Validation("InvalidRunId", "Invalid payroll run ID.");
        }

        var run = await _runRepository.GetByIdAsync(runId.Value, ct);
        if (run == null)
        {
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(_currentUser, run.TenantId);
        if (tenantError is not null)
        {
            return tenantError;
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            run.TenantId,
            "Tenant-wide operational scope is required to recalculate payroll runs."
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        if (run.Status == PayrollRunStatus.Finalized)
        {
            return Error.Conflict(
                "RunFinalized",
                "Finalized payroll runs are immutable and cannot be recalculated."
            );
        }

        var period = await _periodRepository.GetByIdAsync(run.PayrollPeriodId, ct);
        if (period == null)
        {
            return Error.NotFound("PeriodNotFound", "Associated payroll period not found.");
        }

        if (period.Status == PayrollPeriodStatus.Closed)
        {
            return Error.Conflict(
                "PeriodClosed",
                "Cannot recalculate a run belonging to a closed payroll period."
            );
        }

        var allStaff = await _staffRepository.GetAllAsync(ct);
        var eligibleStaff = allStaff
            .Where(s =>
                DateOnly.FromDateTime(s.HireDate) <= period.EndDate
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

        decimal totalGross = 0;
        decimal totalNet = 0;
        int needsReviewCount = 0;

        var recalculatedResults = new List<PayrollEmployeeResult>(eligibleStaff.Count);

        foreach (var staff in eligibleStaff)
        {
            var calcResult = _grossCalculator.Calculate(
                staff,
                compRecords,
                components,
                attendanceRecords,
                period.StartDate,
                period.EndDate,
                run.Id
            );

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
            calcResult.EmployeeResult.NetPayable = statResult.NetPayable;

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

            recalculatedResults.Add(calcResult.EmployeeResult);
            totalGross += calcResult.EmployeeResult.GrossEarnings;
            totalNet += statResult.NetPayable;

            if (calcResult.EmployeeResult.RequiresReview)
            {
                needsReviewCount++;
            }
        }

        await _runRepository.RemoveEmployeeResultsAsync(run.Id, ct);
        run.EmployeeResults.Clear();
        foreach (var result in recalculatedResults)
        {
            run.EmployeeResults.Add(result);
        }

        run.TotalGrossEarnings = totalGross;
        run.TotalNetPayable = totalNet;
        run.TotalEmployeesCount = eligibleStaff.Count;
        run.NeedsReviewCount = needsReviewCount;
        run.RunDate = DateTimeOffset.UtcNow;
        run.Status = needsReviewCount > 0 ? PayrollRunStatus.NeedsReview : PayrollRunStatus.Draft;

        if (!string.IsNullOrWhiteSpace(command.Request.Notes))
        {
            run.Notes = command.Request.Notes.Trim();
        }

        await _runRepository.UpdateRunAsync(run, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Recalculated Payroll Run {RunNumber} ({RunId}). Gross: {TotalGross}, Net: {TotalNet}, Employees: {Count}, NeedsReview: {NeedsReview}",
            run.RunNumber,
            run.Id,
            run.TotalGrossEarnings,
            run.TotalNetPayable,
            run.TotalEmployeesCount,
            run.NeedsReviewCount
        );

        var response = new PayrollRunListResponse(
            _idEncryption.Encrypt(run.Id),
            _idEncryption.Encrypt(period.Id),
            period.Name,
            period.Year,
            period.Month,
            run.RunNumber,
            run.RunDate,
            run.Status,
            run.TotalGrossEarnings,
            run.TotalNetPayable,
            run.TotalEmployeesCount,
            run.NeedsReviewCount,
            run.Notes,
            IsRedacted: false
        );

        return Result<PayrollRunListResponse>.Success(response);
    }
}
