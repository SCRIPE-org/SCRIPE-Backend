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

public sealed record UpdateCompensationRateCommand(string Id, UpdateCompensationRequest Request)
    : ICommand<CompensationRecordResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateCompensationRateCommandValidator
    : AbstractValidator<UpdateCompensationRateCommand>
{
    public UpdateCompensationRateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Compensation record ID is required.");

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

public sealed class UpdateCompensationRateCommandHandler
    : IRequestHandler<UpdateCompensationRateCommand, Result<CompensationRecordResponse>>
{
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateCompensationRateCommandHandler(
        ICompensationRecordRepository compensationRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _compensationRepository = compensationRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CompensationRecordResponse>> Handle(
        UpdateCompensationRateCommand command,
        CancellationToken ct
    )
    {
        var recordId = _idEncryption.TryDecrypt(command.Id);
        if (!recordId.HasValue)
        {
            return Error.Validation("InvalidCompensationId", "Invalid compensation record ID.");
        }

        var record = await _compensationRepository.GetByIdAsync(recordId.Value, ct);
        if (record is null || record.IsDeleted)
        {
            return Error.NotFound("CompensationNotFound", "Compensation record not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                record.TenantId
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
            record.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies modifying this compensation rate."
        );
        if (staffAccess.IsFailure)
        {
            return Error.Forbidden(staffAccess.Error.Code, staffAccess.Error.Message);
        }

        var req = command.Request;

        // If the record remains active, check for conflicts with other active records
        if (req.IsActive)
        {
            var hasOverlap = await _compensationRepository.HasOverlappingRateAsync(
                record.StaffMemberId,
                req.EffectiveFrom,
                req.EffectiveTo,
                excludeId: record.Id,
                ct
            );

            if (hasOverlap)
            {
                return Error.Conflict(
                    "OverlappingRate",
                    "Another active compensation rate overlaps with this employee in the specified date range."
                );
            }
        }

        record.WageBasis = req.WageBasis;
        record.BaseRate = req.BaseRate;
        record.Currency = string.IsNullOrWhiteSpace(req.Currency)
            ? "EGP"
            : req.Currency.Trim().ToUpperInvariant();
        record.EffectiveFrom = req.EffectiveFrom;
        record.EffectiveTo = req.EffectiveTo;
        record.ChangeReason = req.ChangeReason?.Trim();
        record.Notes = req.Notes?.Trim();
        record.IsActive = req.IsActive;

        _compensationRepository.Update(record);
        await _unitOfWork.SaveChangesAsync(ct);

        var updatedRecord = await _compensationRepository.GetByIdAsync(record.Id, ct) ?? record;
        var response = updatedRecord.ToResponse(_ids);

        var canViewSalary =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation.view")
            || _currentUser.HasPermission("employment-contracts.view-salary");

        return Result.Success(canViewSalary ? response : response with { BaseRate = null });
    }
}
