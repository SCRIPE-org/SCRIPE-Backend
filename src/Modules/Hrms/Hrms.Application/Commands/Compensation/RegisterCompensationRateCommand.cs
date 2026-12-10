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
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Compensation;

public sealed record RegisterCompensationRateCommand(RegisterCompensationRequest Request)
    : ICommand<CompensationRecordResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RegisterCompensationRateCommandValidator
    : AbstractValidator<RegisterCompensationRateCommand>
{
    public RegisterCompensationRateCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId)
            .NotEmpty()
            .WithMessage("Staff member ID is required.");

        RuleFor(x => x.Request.WageBasis).IsInEnum().WithMessage("Invalid wage basis.");

        RuleFor(x => x.Request.BaseRate)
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
            x => !string.IsNullOrWhiteSpace(x.Request.ChangeReason),
            () =>
            {
                RuleFor(x => x.Request.ChangeReason!)
                    .MaximumLength(250)
                    .WithMessage("Change reason cannot exceed 250 characters.");
            }
        );

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Notes),
            () =>
            {
                RuleFor(x => x.Request.Notes!)
                    .MaximumLength(2000)
                    .WithMessage("Notes cannot exceed 2000 characters.");
            }
        );
    }
}

public sealed class RegisterCompensationRateCommandHandler
    : IRequestHandler<RegisterCompensationRateCommand, Result<CompensationRecordResponse>>
{
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public RegisterCompensationRateCommandHandler(
        ICompensationRecordRepository compensationRepository,
        IStaffMemberRepository staffRepository,
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _compensationRepository = compensationRepository;
        _staffRepository = staffRepository;
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CompensationRecordResponse>> Handle(
        RegisterCompensationRateCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var staffId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                staff.TenantId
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
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies registering compensation rates for this staff member."
            );
        }

        Guid? sourceContractId = null;
        if (!string.IsNullOrWhiteSpace(req.SourceContractId))
        {
            var parsedContractId = _idEncryption.TryDecrypt(req.SourceContractId);
            if (!parsedContractId.HasValue)
            {
                return Error.Validation("InvalidContractId", "Invalid source contract ID.");
            }

            var contract = await _contractRepository.GetByIdAsync(parsedContractId.Value, ct);
            if (contract is null || contract.StaffMemberId != staff.Id)
            {
                return Error.Validation(
                    "ContractMismatch",
                    "Source contract does not belong to the specified employee."
                );
            }

            sourceContractId = parsedContractId.Value;
        }

        // Check for active overlapping rate in date interval
        var hasOverlap = await _compensationRepository.HasOverlappingRateAsync(
            staff.Id,
            req.EffectiveFrom,
            req.EffectiveTo,
            excludeId: null,
            ct
        );

        if (hasOverlap)
        {
            return Error.Conflict(
                "OverlappingRate",
                "An active compensation rate already exists for this employee in the specified date range. Please close or adjust existing rates first."
            );
        }

        var record = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = staff.TenantId,
            StaffMemberId = staff.Id,
            WageBasis = req.WageBasis,
            BaseRate = req.BaseRate,
            Currency = string.IsNullOrWhiteSpace(req.Currency)
                ? "EGP"
                : req.Currency.Trim().ToUpperInvariant(),
            EffectiveFrom = req.EffectiveFrom,
            EffectiveTo = req.EffectiveTo,
            SourceContractId = sourceContractId,
            ChangeReason = req.ChangeReason?.Trim(),
            Notes = req.Notes?.Trim(),
            IsActive = true,
        };

        await _compensationRepository.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Fetch back to load navigation if source contract is attached
        var savedRecord = await _compensationRepository.GetByIdAsync(record.Id, ct) ?? record;
        var response = savedRecord.ToResponse(_ids);

        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation.view")
            || _currentUser.HasPermission("employment-contracts.view-salary");

        return Result.Success(canViewSalary ? response : response with { BaseRate = null });
    }
}
