using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Compensation;

/// <summary>
/// Creates a future effective-dated revision of an active compensation component, closing out
/// the superseded record prior to <c>EffectiveFrom</c> while preserving historical payroll snapshots.
/// </summary>
public sealed record ReviseCompensationComponentCommand(
    string Id,
    ReviseCompensationComponentRequest Request
) : ICommand<CompensationComponentResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ReviseCompensationComponentCommandValidator
    : AbstractValidator<ReviseCompensationComponentCommand>
{
    public ReviseCompensationComponentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Component ID is required.");

        RuleFor(x => x.Request.Amount)
            .GreaterThan(0)
            .WithMessage("Amount must be greater than 0.")
            .LessThanOrEqualTo(999_999_999_999.99m)
            .WithMessage("Amount exceeds maximum allowed limit.")
            .Must(a => decimal.Round(a, 2) == a)
            .WithMessage("Amount supports at most 2 decimal places.");

        RuleFor(x => x.Request.Currency)
            .NotEmpty()
            .WithMessage("Currency code is required.")
            .MaximumLength(10)
            .WithMessage("Currency code cannot exceed 10 characters.");

        RuleFor(x => x.Request.EffectiveFrom)
            .NotEmpty()
            .WithMessage("Effective from date is required.");

        When(
            x => x.Request.EffectiveTo.HasValue,
            () =>
            {
                RuleFor(x => x.Request.EffectiveTo!.Value)
                    .GreaterThanOrEqualTo(x => x.Request.EffectiveFrom)
                    .WithMessage("Effective to date must be on or after effective from date.");
            }
        );

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Title),
            () =>
            {
                RuleFor(x => x.Request.Title!)
                    .MaximumLength(150)
                    .WithMessage("Title cannot exceed 150 characters.");
            }
        );

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Code),
            () =>
            {
                RuleFor(x => x.Request.Code!)
                    .MaximumLength(50)
                    .WithMessage("Classification code cannot exceed 50 characters.");
            }
        );
    }
}

public sealed class ReviseCompensationComponentCommandHandler
    : IRequestHandler<ReviseCompensationComponentCommand, Result<CompensationComponentResponse>>
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IPayrollRunRepository? _payrollRunRepository;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ReviseCompensationComponentCommandHandler(
        ICompensationComponentRepository componentRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IPayrollRunRepository? payrollRunRepository = null,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _componentRepository = componentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _payrollRunRepository = payrollRunRepository;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CompensationComponentResponse>> Handle(
        ReviseCompensationComponentCommand command,
        CancellationToken ct
    )
    {
        var componentId = _idEncryption.TryDecrypt(command.Id);
        if (!componentId.HasValue)
        {
            return Error.Validation("InvalidComponentId", "Invalid compensation component ID.");
        }

        var existing = await _componentRepository.GetByIdAsync(componentId.Value, ct);
        if (existing is null)
        {
            return Error.NotFound("ComponentNotFound", "Compensation component not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                existing.TenantId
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

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepository,
            _scopeResolver,
            _currentUser,
            existing.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies revising this compensation component."
        );
        if (staffAccess.IsFailure)
        {
            return Error.Forbidden(staffAccess.Error.Code, staffAccess.Error.Message);
        }

        if (existing.Status != CompensationComponentStatus.Active)
        {
            return Error.Validation(
                "CannotReviseInactive",
                "Only active compensation components can be revised."
            );
        }

        var req = command.Request;
        if (req.EffectiveFrom <= existing.EffectiveFrom)
        {
            return Error.Validation(
                "RevisionEffectiveDateTooEarly",
                $"Revision effective date must be strictly after the existing component start date ({existing.EffectiveFrom:yyyy-MM-dd})."
            );
        }

        if (req.EffectiveTo.HasValue && req.EffectiveTo.Value < req.EffectiveFrom)
        {
            return Error.Validation(
                "InvalidEffectiveWindow",
                "Effective to date must be on or after effective from date."
            );
        }

        if (_payrollRunRepository != null)
        {
            var runs = await _payrollRunRepository.ListRunsAsync(ct: ct);
            var revEnd = req.EffectiveTo ?? DateOnly.MaxValue;

            var finalizedOverlap = runs.Where(r =>
                    r.TenantId == existing.TenantId
                    && !r.IsDeleted
                    && r.Status == PayrollRunStatus.Finalized
                    && r.PayrollPeriod != null
                    && r.PayrollPeriod.EndDate >= req.EffectiveFrom
                    && r.PayrollPeriod.StartDate <= revEnd
                )
                .OrderByDescending(r => r.PayrollPeriod!.EndDate)
                .FirstOrDefault();

            if (finalizedOverlap?.PayrollPeriod != null)
            {
                return Error.Conflict(
                    "RevisionOverlapsFinalizedPayroll",
                    $"Revised effective date must be after finalized payroll period ending {finalizedOverlap.PayrollPeriod.EndDate:yyyy-MM-dd}."
                );
            }
        }

        var revisedComponent = await _unitOfWork.ExecuteInTransactionAsync(
            async innerCt =>
            {
                var cutoffDate = req.EffectiveFrom.AddDays(-1);
                if (
                    !existing.EffectiveTo.HasValue
                    || existing.EffectiveTo.Value >= req.EffectiveFrom
                )
                {
                    existing.EffectiveTo = cutoffDate;
                    _componentRepository.Update(existing);
                }

                var created = new CompensationComponent
                {
                    Id = Guid.NewGuid(),
                    TenantId = existing.TenantId,
                    StaffMemberId = existing.StaffMemberId,
                    Category = req.Category ?? existing.Category,
                    Frequency = req.Frequency ?? existing.Frequency,
                    Title = string.IsNullOrWhiteSpace(req.Title)
                        ? existing.Title
                        : req.Title.Trim(),
                    Code =
                        req.Code != null
                            ? (string.IsNullOrWhiteSpace(req.Code) ? null : req.Code.Trim())
                            : existing.Code,
                    Amount = req.Amount,
                    Currency = string.IsNullOrWhiteSpace(req.Currency)
                        ? existing.Currency
                        : req.Currency.Trim().ToUpperInvariant(),
                    EffectiveFrom = req.EffectiveFrom,
                    EffectiveTo = req.EffectiveTo,
                    IsTaxable = req.IsTaxable ?? existing.IsTaxable,
                    IsSubjectToSocialInsurance = req.IsSubjectToSocialInsurance
                        ?? existing.IsSubjectToSocialInsurance,
                    Status = CompensationComponentStatus.Active,
                };

                await _componentRepository.AddAsync(created, innerCt);
                await _unitOfWork.SaveChangesAsync(innerCt);
                return created;
            },
            ct
        );

        var response = revisedComponent.ToResponse(_ids);

        var canViewAmount =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation-components.view")
            || _currentUser.HasPermission("compensation.view");

        return Result.Success(canViewAmount ? response : response with { Amount = null });
    }
}
