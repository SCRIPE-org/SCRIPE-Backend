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

public sealed record CreatePayrollPeriodCommand(CreatePayrollPeriodRequest Request)
    : ICommand<PayrollPeriodResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreatePayrollPeriodCommandValidator
    : AbstractValidator<CreatePayrollPeriodCommand>
{
    public CreatePayrollPeriodCommandValidator()
    {
        RuleFor(x => x.Request.Year)
            .InclusiveBetween(2020, 2100)
            .WithMessage("Year must be between 2020 and 2100.");

        RuleFor(x => x.Request.Month)
            .InclusiveBetween(1, 12)
            .WithMessage("Month must be between 1 and 12.");

        When(
            x => x.Request.StartDate.HasValue && x.Request.EndDate.HasValue,
            () =>
            {
                RuleFor(x => x.Request.EndDate!.Value)
                    .GreaterThanOrEqualTo(x => x.Request.StartDate!.Value)
                    .WithMessage("End date must be on or after start date.");
            }
        );
    }
}

public sealed class CreatePayrollPeriodCommandHandler
    : IRequestHandler<CreatePayrollPeriodCommand, Result<PayrollPeriodResponse>>
{
    private readonly IPayrollPeriodRepository _periodRepository;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<CreatePayrollPeriodCommandHandler> _logger;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreatePayrollPeriodCommandHandler(
        IPayrollPeriodRepository periodRepository,
        IHrmsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<CreatePayrollPeriodCommandHandler> logger,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _periodRepository = periodRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PayrollPeriodResponse>> Handle(
        CreatePayrollPeriodCommand command,
        CancellationToken ct
    )
    {
        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            null,
            "Tenant-wide operational scope is required to create payroll periods."
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var req = command.Request;
        int daysInMonth = DateTime.DaysInMonth(req.Year, req.Month);
        var startDate = req.StartDate ?? new DateOnly(req.Year, req.Month, 1);
        var endDate = req.EndDate ?? new DateOnly(req.Year, req.Month, daysInMonth);

        var existing = await _periodRepository.GetByYearAndMonthAsync(req.Year, req.Month, ct);
        if (existing != null)
        {
            return Error.Conflict(
                "PeriodExists",
                $"Payroll period for {req.Year}-{req.Month:D2} already exists."
            );
        }

        string name = !string.IsNullOrWhiteSpace(req.Name)
            ? req.Name.Trim()
            : new DateTime(req.Year, req.Month, 1).ToString("MMMM yyyy");

        var period = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Year = req.Year,
            Month = req.Month,
            StartDate = startDate,
            EndDate = endDate,
            Name = name,
            Status = PayrollPeriodStatus.Open,
        };

        await _periodRepository.AddAsync(period, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created PayrollPeriod {PeriodId} for {PeriodName}",
            period.Id,
            period.Name
        );

        var response = new PayrollPeriodResponse(
            _idEncryption.Encrypt(period.Id),
            period.Year,
            period.Month,
            period.StartDate,
            period.EndDate,
            period.Name,
            period.Status,
            RunsCount: 0,
            LatestRunId: null,
            LatestRunStatus: null
        );

        return Result.Success(response);
    }
}
