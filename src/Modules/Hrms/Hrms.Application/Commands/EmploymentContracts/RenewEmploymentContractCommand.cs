using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EmploymentContracts;

public sealed record RenewEmploymentContractCommand(RenewEmploymentContractRequest Request)
    : ICommand<EmploymentContractResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RenewEmploymentContractCommandValidator
    : AbstractValidator<RenewEmploymentContractCommand>
{
    public RenewEmploymentContractCommandValidator()
    {
        RuleFor(x => x.Request.PreviousContractId)
            .NotEmpty()
            .WithMessage("Previous contract ID is required.");

        RuleFor(x => x.Request.AmendmentReason)
            .NotEmpty()
            .WithMessage("Renewal or amendment reason is required.")
            .MaximumLength(500)
            .WithMessage("Amendment reason cannot exceed 500 characters.");

        RuleFor(x => x.Request.ContractType)
            .NotEmpty()
            .WithMessage("Contract type is required.")
            .Must(type => Enum.TryParse<EmploymentContractType>(type, true, out _))
            .WithMessage("Invalid contract type.");

        RuleFor(x => x.Request.StartDate).NotEmpty().WithMessage("Start date is required.");

        When(
            x => x.Request.EndDate.HasValue,
            () =>
            {
                RuleFor(x => x.Request.EndDate!.Value)
                    .GreaterThanOrEqualTo(x => x.Request.StartDate)
                    .WithMessage("End date must be on or after start date.");
            }
        );

        When(
            x => x.Request.WorkingHoursPerWeek.HasValue,
            () =>
            {
                RuleFor(x => x.Request.WorkingHoursPerWeek!.Value)
                    .GreaterThan(0)
                    .WithMessage("Working hours per week must be greater than 0.")
                    .LessThanOrEqualTo(168)
                    .WithMessage("Working hours per week cannot exceed 168.");
            }
        );

        When(
            x => x.Request.NoticePeriodDays.HasValue,
            () =>
            {
                RuleFor(x => x.Request.NoticePeriodDays!.Value)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Notice period days cannot be negative.");
            }
        );

        When(
            x => x.Request.BaseSalary.HasValue,
            () =>
            {
                RuleFor(x => x.Request.BaseSalary!.Value)
                    .GreaterThan(0)
                    .WithMessage("Amount must be greater than 0.")
                    .LessThanOrEqualTo(999_999_999_999.99m)
                    .WithMessage("Amount exceeds maximum allowed limit.")
                    .Must(a => decimal.Round(a, 2) == a)
                    .WithMessage("Amount supports at most 2 decimal places.");
            }
        );
    }
}

public sealed class RenewEmploymentContractCommandHandler
    : IRequestHandler<RenewEmploymentContractCommand, Result<EmploymentContractResponse>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IMediaFileOwnershipReader? _mediaOwnershipReader;

    public RenewEmploymentContractCommandHandler(
        IEmploymentContractRepository contractRepository,
        IStaffMemberRepository staffRepository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IServiceProvider serviceProvider
    )
    {
        _contractRepository = contractRepository;
        _staffRepository = staffRepository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _mediaOwnershipReader =
            serviceProvider.GetService(typeof(IMediaFileOwnershipReader))
            as IMediaFileOwnershipReader;
    }

    public async Task<Result<EmploymentContractResponse>> Handle(
        RenewEmploymentContractCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var prevContractId = _idEncryption.TryDecrypt(req.PreviousContractId);
        if (!prevContractId.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid previous contract ID.");
        }

        var prevContract = await _contractRepository.GetByIdAsync(prevContractId.Value, ct);
        if (prevContract is null)
        {
            return Error.NotFound("NotFound", "Previous contract not found.");
        }

        var staff = await _staffRepository.GetByIdAsync(prevContract.StaffMemberId, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Associated staff member not found.");
        }

        if (!Enum.TryParse<EmploymentContractType>(req.ContractType, true, out var contractType))
        {
            return Error.Validation("InvalidType", "Invalid contract type.");
        }

        if (
            (
                contractType == EmploymentContractType.FixedTerm
                || contractType == EmploymentContractType.Temporary
                || contractType == EmploymentContractType.Probationary
            ) && !req.EndDate.HasValue
        )
        {
            return Error.Validation(
                "MissingEndDate",
                $"{contractType} contracts must specify an end date."
            );
        }

        // Determine contract number
        var contractNumber = req.ContractNumber?.Trim();
        if (string.IsNullOrWhiteSpace(contractNumber))
        {
            contractNumber = await _contractRepository.GenerateNextContractNumberAsync(
                _currentUser.TenantId,
                ct
            );
        }
        else
        {
            var exists = await _contractRepository.ContractNumberExistsAsync(
                _currentUser.TenantId,
                contractNumber,
                null,
                ct
            );
            if (exists)
            {
                return Error.Conflict(
                    "DuplicateContractNumber",
                    $"Contract number '{contractNumber}' already exists."
                );
            }
        }

        // Validate optional media attachment
        Guid? mediaId = null;
        if (!string.IsNullOrWhiteSpace(req.DocumentMediaId))
        {
            mediaId = _idEncryption.TryDecrypt(req.DocumentMediaId);
            if (!mediaId.HasValue)
            {
                return Error.Validation("InvalidMediaId", "Invalid document media ID.");
            }

            if (_mediaOwnershipReader is not null)
            {
                var descriptor = await _mediaOwnershipReader.GetAsync(mediaId.Value, ct);
                if (descriptor is null)
                {
                    return Error.NotFound(
                        "MediaNotFound",
                        "Document media file not found or not accessible."
                    );
                }
            }
        }

        // Decrypt optional JobGradeId
        Guid? jobGradeId = null;
        if (!string.IsNullOrWhiteSpace(req.JobGradeId))
        {
            jobGradeId = _idEncryption.TryDecrypt(req.JobGradeId);
        }

        // Mark previous contract as Renewed and inactive
        prevContract.Status = EmploymentContractStatus.Renewed;
        prevContract.IsActive = false;
        _contractRepository.Update(prevContract);

        // Also ensure any other active contract for this staff member is deactivated
        var otherActive = await _contractRepository.GetActiveContractByStaffMemberIdAsync(
            staff.Id,
            ct
        );
        if (otherActive is not null && otherActive.Id != prevContract.Id)
        {
            otherActive.IsActive = false;
            _contractRepository.Update(otherActive);
        }

        var newContract = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            StaffMemberId = staff.Id,
            ContractNumber = contractNumber,
            ContractType = contractType,
            Status = EmploymentContractStatus.Active,
            StartDate = req.StartDate.Date,
            EndDate = req.EndDate?.Date,
            SignedDate = req.SignedDate?.Date,
            JobTitle = req.JobTitle?.Trim() ?? prevContract.JobTitle,
            JobGradeId = jobGradeId ?? prevContract.JobGradeId,
            LegalEmployerName = req.LegalEmployerName?.Trim() ?? prevContract.LegalEmployerName,
            WorkingHoursPerWeek = req.WorkingHoursPerWeek ?? prevContract.WorkingHoursPerWeek,
            NoticePeriodDays = req.NoticePeriodDays ?? prevContract.NoticePeriodDays,
            BaseSalary = req.BaseSalary ?? prevContract.BaseSalary,
            Currency = string.IsNullOrWhiteSpace(req.Currency)
                ? (prevContract.Currency ?? "EGP")
                : req.Currency.Trim().ToUpperInvariant(),
            DocumentMediaId = mediaId,
            DocumentFileName = req.DocumentFileName?.Trim(),
            Notes = req.Notes?.Trim(),
            PreviousContractId = prevContract.Id,
            AmendmentReason = req.AmendmentReason.Trim(),
            IsActive = true,
        };

        await _contractRepository.AddAsync(newContract, ct);

        // Record provenance in lifecycle timeline
        var lifecycleChange = new EmploymentLifecycleChange
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            StaffMemberId = staff.Id,
            ChangeType = "ContractRenewed",
            EffectiveDate = newContract.StartDate,
            Reason = req.AmendmentReason.Trim(),
            Notes = newContract.Notes,
            PreviousSummary =
                $"Previous Contract: {prevContract.ContractNumber} ({prevContract.ContractType}), Term: {prevContract.StartDate:yyyy-MM-dd} to {(prevContract.EndDate.HasValue ? prevContract.EndDate.Value.ToString("yyyy-MM-dd") : "Indefinite")}",
            NewSummary =
                $"Renewed Contract: {newContract.ContractNumber} ({newContract.ContractType}), Term: {newContract.StartDate:yyyy-MM-dd} to {(newContract.EndDate.HasValue ? newContract.EndDate.Value.ToString("yyyy-MM-dd") : "Indefinite")}, Reason: {req.AmendmentReason.Trim()}",
        };
        await _lifecycleRepository.AddAsync(lifecycleChange, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        var response = newContract.ToResponse(_ids);
        return Result.Success(response);
    }
}
