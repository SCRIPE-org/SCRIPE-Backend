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

namespace Hrms.Application.Commands.EmploymentContracts;

public sealed record CreateEmploymentContractCommand(CreateEmploymentContractRequest Request)
    : ICommand<EmploymentContractResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateEmploymentContractCommandValidator
    : AbstractValidator<CreateEmploymentContractCommand>
{
    public CreateEmploymentContractCommandValidator()
    {
        RuleFor(x => x.Request.StaffMemberId)
            .NotEmpty()
            .WithMessage("Staff member ID is required.");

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

public sealed class CreateEmploymentContractCommandHandler
    : IRequestHandler<CreateEmploymentContractCommand, Result<EmploymentContractResponse>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IMediaFileOwnershipReader? _mediaOwnershipReader;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly ICompensationRecordRepository? _compensationRepository;

    public CreateEmploymentContractCommandHandler(
        IEmploymentContractRepository contractRepository,
        IStaffMemberRepository staffRepository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IMediaFileOwnershipReader? mediaOwnershipReader = null,
        ICompensationRecordRepository? compensationRepository = null
    )
    {
        _contractRepository = contractRepository;
        _staffRepository = staffRepository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _mediaOwnershipReader = mediaOwnershipReader;
        _scopeResolver = scopeResolver;
        _compensationRepository = compensationRepository;
    }

    public async Task<Result<EmploymentContractResponse>> Handle(
        CreateEmploymentContractCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var staffId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("NotFound", "Staff member not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies creating contracts for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        if (!Enum.TryParse<EmploymentContractType>(req.ContractType, true, out var contractType))
        {
            return Error.Validation("InvalidType", "Invalid contract type.");
        }

        // Validate FixedTerm / Temporary / Probationary contracts have EndDate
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

        // If this new contract is Active, archive prior active contracts for this staff member
        var activeContract = await _contractRepository.GetActiveContractByStaffMemberIdAsync(
            staff.Id,
            ct
        );
        if (activeContract is not null)
        {
            activeContract.IsActive = false;
            _contractRepository.Update(activeContract);
        }

        var contract = new EmploymentContract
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
            JobTitle = req.JobTitle?.Trim() ?? staff.JobTitle,
            JobGradeId = jobGradeId ?? staff.JobGradeId,
            LegalEmployerName = req.LegalEmployerName?.Trim(),
            WorkingHoursPerWeek = req.WorkingHoursPerWeek,
            NoticePeriodDays = req.NoticePeriodDays,
            BaseSalary = req.BaseSalary,
            Currency = string.IsNullOrWhiteSpace(req.Currency)
                ? "EGP"
                : req.Currency.Trim().ToUpperInvariant(),
            DocumentMediaId = mediaId,
            DocumentFileName = req.DocumentFileName?.Trim(),
            Notes = req.Notes?.Trim(),
            IsActive = true,
        };

        await _contractRepository.AddAsync(contract, ct);
        await ContractCompensationSyncHelper.SyncFromActiveContractAsync(
            _compensationRepository,
            contract,
            $"Synced from employment contract {contract.ContractNumber}",
            ct
        );

        // Record provenance in lifecycle change timeline
        var lifecycleChange = new EmploymentLifecycleChange
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            StaffMemberId = staff.Id,
            ChangeType = "ContractCreated",
            EffectiveDate = contract.StartDate,
            Reason = $"Contract {contract.ContractNumber} created",
            Notes = contract.Notes,
            PreviousSummary = activeContract is not null
                ? $"Previous Active Contract: {activeContract.ContractNumber}"
                : "No previous active contract",
            NewSummary =
                $"Contract: {contract.ContractNumber} ({contract.ContractType}), Term: {contract.StartDate:yyyy-MM-dd} to {(contract.EndDate.HasValue ? contract.EndDate.Value.ToString("yyyy-MM-dd") : "Indefinite")}, Hours: {contract.WorkingHoursPerWeek ?? 40}h/wk",
        };
        await _lifecycleRepository.AddAsync(lifecycleChange, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        var response = contract.ToResponse(_ids);
        return Result.Success(response);
    }
}
