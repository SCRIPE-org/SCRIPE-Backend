using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Commands.Payroll;

public sealed record GenerateDraftPayrollRunCommand(GenerateDraftPayrollRunRequest Request)
    : ICommand<PayrollRunListResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class GenerateDraftPayrollRunCommandValidator
    : AbstractValidator<GenerateDraftPayrollRunCommand>
{
    public GenerateDraftPayrollRunCommandValidator()
    {
        RuleFor(x => x.Request.PayrollPeriodId)
            .NotEmpty()
            .WithMessage("Payroll period ID is required.");

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Notes),
            () =>
            {
                RuleFor(x => x.Request.Notes!)
                    .MaximumLength(500)
                    .WithMessage("Notes cannot exceed 500 characters.");
            }
        );
    }
}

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
        ILogger<GenerateDraftPayrollRunCommandHandler> logger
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

        int runCount = await _runRepository.GetRunCountForPeriodAsync(period.Id, ct);
        string runNumber = $"PR-{period.Year}-{period.Month:D2}-{runCount + 1:D2}";
        var runId = Guid.NewGuid();

        var run = new PayrollRun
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
                DateOnly.FromDateTime(s.HireDate) <= period.EndDate
                && (
                    !s.EndDate.HasValue
                    || DateOnly.FromDateTime(s.EndDate.Value) >= period.StartDate
                )
            )
            .ToList();

        var staffIds = eligibleStaff.Select(s => s.Id).ToList();

        var compRecords = await _compensationRepository.GetRatesForPeriodAsync(
            staffIds,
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

            var personalRecord = await _personalRecordRepository.GetByStaffMemberIdAsync(
                staff.Id,
                ct
            );
            var staffComponents = components.Where(c => c.StaffMemberId == staff.Id).ToList();

            var statResult = _statutoryCalculator.Calculate(
                calcResult.EmployeeResult.GrossEarnings,
                calcResult.EmployeeResult.BaseRate,
                isSubjectToInsurance: true,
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

            run.EmployeeResults.Add(calcResult.EmployeeResult);
            totalGross += calcResult.EmployeeResult.GrossEarnings;
            totalNet += statResult.NetPayable;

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
