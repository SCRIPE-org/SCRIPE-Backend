using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EmploymentContracts;

public sealed record UpdateEmploymentContractDraftCommand(
    string ContractId,
    UpdateEmploymentContractDraftRequest Request
) : ICommand<EmploymentContractResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateEmploymentContractDraftCommandValidator
    : AbstractValidator<UpdateEmploymentContractDraftCommand>
{
    public UpdateEmploymentContractDraftCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty().WithMessage("Contract ID is required.");

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.ContractType),
            () =>
            {
                RuleFor(x => x.Request.ContractType!)
                    .Must(type => Enum.TryParse<EmploymentContractType>(type, true, out _))
                    .WithMessage("Invalid contract type.");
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

public sealed class UpdateEmploymentContractDraftCommandHandler
    : IRequestHandler<UpdateEmploymentContractDraftCommand, Result<EmploymentContractResponse>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly IMediaFileOwnershipReader? _mediaOwnershipReader;
    private readonly ICurrentUser? _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateEmploymentContractDraftCommandHandler(
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IMediaFileOwnershipReader? mediaOwnershipReader = null
    )
    {
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _mediaOwnershipReader = mediaOwnershipReader;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<EmploymentContractResponse>> Handle(
        UpdateEmploymentContractDraftCommand command,
        CancellationToken ct
    )
    {
        var contractId = _idEncryption.TryDecrypt(command.ContractId);
        if (!contractId.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid contract ID.");
        }

        var contract = await _contractRepository.GetByIdAsync(contractId.Value, ct);
        if (contract is null || contract.IsDeleted)
        {
            return Error.NotFound("NotFound", "Contract not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            contract.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepository,
            _scopeResolver,
            _currentUser,
            contract.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies modifying this employment contract."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        var req = command.Request;

        // If not Draft, core terms are immutable
        if (contract.Status != EmploymentContractStatus.Draft)
        {
            var attemptsToChangeCoreTerms =
                (
                    !string.IsNullOrWhiteSpace(req.ContractType)
                    && req.ContractType != contract.ContractType.ToString()
                )
                || (req.StartDate.HasValue && req.StartDate.Value.Date != contract.StartDate.Date)
                || (req.EndDate.HasValue && req.EndDate.Value.Date != contract.EndDate?.Date)
                || (req.BaseSalary.HasValue && req.BaseSalary.Value != contract.BaseSalary)
                || (
                    !string.IsNullOrWhiteSpace(req.Currency)
                    && !string.Equals(
                        req.Currency.Trim(),
                        contract.Currency,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

            if (attemptsToChangeCoreTerms)
            {
                return Error.Validation(
                    "ImmutableTerms",
                    "Signed and active contracts cannot have core terms edited directly; create a linked renewal or amendment instead."
                );
            }
        }
        else
        {
            // Fully editable in Draft
            if (
                !string.IsNullOrWhiteSpace(req.ContractType)
                && Enum.TryParse<EmploymentContractType>(req.ContractType, true, out var ctType)
            )
            {
                contract.ContractType = ctType;
            }

            if (req.StartDate.HasValue)
            {
                contract.StartDate = req.StartDate.Value.Date;
            }

            if (req.EndDate.HasValue)
            {
                contract.EndDate = req.EndDate.Value.Date;
            }

            if (contract.EndDate.HasValue && contract.EndDate.Value.Date < contract.StartDate.Date)
            {
                return Error.Validation(
                    "InvalidDates",
                    "Contract end date cannot be earlier than contract start date."
                );
            }

            if (req.BaseSalary.HasValue)
            {
                contract.BaseSalary = req.BaseSalary.Value;
            }

            if (!string.IsNullOrWhiteSpace(req.ContractNumber))
            {
                contract.ContractNumber = req.ContractNumber.Trim();
            }
        }

        // Common editable metadata
        if (req.SignedDate.HasValue)
        {
            contract.SignedDate = req.SignedDate.Value.Date;
        }

        if (req.JobTitle != null)
        {
            contract.JobTitle = req.JobTitle.Trim();
        }

        if (req.LegalEmployerName != null)
        {
            contract.LegalEmployerName = req.LegalEmployerName.Trim();
        }

        if (req.WorkingHoursPerWeek.HasValue)
        {
            contract.WorkingHoursPerWeek = req.WorkingHoursPerWeek.Value;
        }

        if (req.NoticePeriodDays.HasValue)
        {
            contract.NoticePeriodDays = req.NoticePeriodDays.Value;
        }

        if (req.Currency != null)
        {
            contract.Currency = req.Currency.Trim().ToUpperInvariant();
        }

        if (req.Notes != null)
        {
            contract.Notes = req.Notes.Trim();
        }

        if (req.DocumentFileName != null)
        {
            contract.DocumentFileName = req.DocumentFileName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(req.DocumentMediaId))
        {
            var mediaId = _idEncryption.TryDecrypt(req.DocumentMediaId);
            if (mediaId.HasValue)
            {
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
                contract.DocumentMediaId = mediaId.Value;
            }
        }

        _contractRepository.Update(contract);
        await _unitOfWork.SaveChangesAsync(ct);

        var response = contract.ToResponse(_ids);
        return Result.Success(response);
    }
}
