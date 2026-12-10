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

public sealed record UpdateCompensationComponentCommand(
    string Id,
    UpdateCompensationComponentRequest Request
) : ICommand<CompensationComponentResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateCompensationComponentCommandValidator
    : AbstractValidator<UpdateCompensationComponentCommand>
{
    public UpdateCompensationComponentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Component ID is required.");

        RuleFor(x => x.Request.Title)
            .NotEmpty()
            .WithMessage("Title is required.")
            .MaximumLength(150)
            .WithMessage("Title cannot exceed 150 characters.");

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

        RuleFor(x => x.Request.Status).IsInEnum().WithMessage("Invalid status.");
    }
}

public sealed class UpdateCompensationComponentCommandHandler
    : IRequestHandler<UpdateCompensationComponentCommand, Result<CompensationComponentResponse>>
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IPayrollRunRepository? _payrollRunRepository;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateCompensationComponentCommandHandler(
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
        UpdateCompensationComponentCommand command,
        CancellationToken ct
    )
    {
        var componentId = _idEncryption.TryDecrypt(command.Id);
        if (!componentId.HasValue)
        {
            return Error.Validation("InvalidComponentId", "Invalid compensation component ID.");
        }

        var component = await _componentRepository.GetByIdAsync(componentId.Value, ct);
        if (component is null)
        {
            return Error.NotFound("ComponentNotFound", "Compensation component not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                component.TenantId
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
            component.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies modifying this compensation component."
        );
        if (staffAccess.IsFailure)
        {
            return Error.Forbidden(staffAccess.Error.Code, staffAccess.Error.Message);
        }

        if (component.Status == CompensationComponentStatus.Cancelled)
        {
            return Error.Validation(
                "CannotUpdateCancelled",
                "Cancelled compensation components cannot be edited."
            );
        }

        var req = command.Request;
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
            var existingEnd = component.EffectiveTo ?? DateOnly.MaxValue;
            var newEnd = req.EffectiveTo ?? DateOnly.MaxValue;

            var finalizedOverlap = runs.Any(r =>
                r.TenantId == component.TenantId
                && !r.IsDeleted
                && r.Status == PayrollRunStatus.Finalized
                && r.PayrollPeriod != null
                && (
                    (
                        r.PayrollPeriod.StartDate <= existingEnd
                        && r.PayrollPeriod.EndDate >= component.EffectiveFrom
                    )
                    || (
                        r.PayrollPeriod.StartDate <= newEnd
                        && r.PayrollPeriod.EndDate >= req.EffectiveFrom
                    )
                )
            );

            if (finalizedOverlap)
            {
                return Error.Conflict(
                    "FinalizedPayrollSnapshotLocked",
                    "Cannot directly edit a compensation component covered by a finalized payroll run. Create an effective-dated revision for future periods instead."
                );
            }
        }

        if (req.Category.HasValue)
        {
            component.Category = req.Category.Value;
        }
        if (req.Frequency.HasValue)
        {
            component.Frequency = req.Frequency.Value;
        }
        component.Title = req.Title.Trim();
        component.Code = req.Code?.Trim();
        component.Amount = req.Amount;
        component.Currency = string.IsNullOrWhiteSpace(req.Currency)
            ? "EGP"
            : req.Currency.Trim().ToUpperInvariant();
        component.EffectiveFrom = req.EffectiveFrom;
        component.EffectiveTo = req.EffectiveTo;
        component.IsTaxable = req.IsTaxable;
        component.IsSubjectToSocialInsurance = req.IsSubjectToSocialInsurance;
        component.Status = req.Status;

        _componentRepository.Update(component);
        await _unitOfWork.SaveChangesAsync(ct);

        var response = component.ToResponse(_ids);

        var canViewAmount =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation-components.view")
            || _currentUser.HasPermission("compensation.view");

        return Result.Success(canViewAmount ? response : response with { Amount = null });
    }
}
