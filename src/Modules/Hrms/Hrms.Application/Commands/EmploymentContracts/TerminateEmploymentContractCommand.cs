using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EmploymentContracts;

public sealed record TerminateEmploymentContractCommand(
    string ContractId,
    TerminateEmploymentContractRequest Request
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class TerminateEmploymentContractCommandValidator
    : AbstractValidator<TerminateEmploymentContractCommand>
{
    public TerminateEmploymentContractCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty().WithMessage("Contract ID is required.");

        RuleFor(x => x.Request.TerminationDate)
            .NotEmpty()
            .WithMessage("Termination date is required.");

        RuleFor(x => x.Request.Reason)
            .NotEmpty()
            .WithMessage("Termination reason is required.")
            .MaximumLength(200)
            .WithMessage("Reason cannot exceed 200 characters.");
    }
}

public sealed class TerminateEmploymentContractCommandHandler
    : IRequestHandler<TerminateEmploymentContractCommand, Result>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly ICompensationRecordRepository? _compensationRepository;

    public TerminateEmploymentContractCommandHandler(
        IEmploymentContractRepository contractRepository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        ICompensationRecordRepository? compensationRepository = null
    )
    {
        _contractRepository = contractRepository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
        _compensationRepository = compensationRepository;
    }

    public async Task<Result> Handle(
        TerminateEmploymentContractCommand command,
        CancellationToken ct
    )
    {
        var contractId = _idEncryption.TryDecrypt(command.ContractId);
        if (!contractId.HasValue)
        {
            return Result.Failure(Error.Validation("InvalidId", "Invalid contract ID."));
        }

        var contract = await _contractRepository.GetByIdAsync(contractId.Value, ct);
        if (contract is null)
        {
            return Result.Failure(Error.NotFound("NotFound", "Contract not found."));
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            contract.TenantId
        );
        if (tenantError is not null)
        {
            return Result.Failure(tenantError);
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepository,
            _scopeResolver,
            _currentUser,
            contract.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies terminating this employment contract."
        );
        if (staffAccess.IsFailure)
        {
            return Result.Failure(staffAccess.Error);
        }

        var req = command.Request;
        if (contract.StartDate != default && req.TerminationDate.Date < contract.StartDate.Date)
        {
            return Result.Failure(
                Error.Validation(
                    "InvalidTerminationDate",
                    $"Contract termination date ({req.TerminationDate:yyyy-MM-dd}) cannot be earlier than contract start date ({contract.StartDate:yyyy-MM-dd})."
                )
            );
        }

        contract.Status = EmploymentContractStatus.Terminated;
        contract.IsActive = false;
        contract.EndDate = req.TerminationDate.Date;
        _contractRepository.Update(contract);

        // Close any active compensation records synced from this terminated contract
        if (_compensationRepository is not null)
        {
            var termDateOnly = DateOnly.FromDateTime(req.TerminationDate.Date);
            var staffComps = await _compensationRepository.GetByStaffMemberIdAsync(
                contract.StaffMemberId,
                ct
            );
            foreach (var comp in staffComps)
            {
                if (
                    !comp.IsDeleted
                    && comp.SourceContractId == contract.Id
                    && comp.IsActive
                    && (!comp.EffectiveTo.HasValue || comp.EffectiveTo.Value > termDateOnly)
                )
                {
                    comp.EffectiveTo = termDateOnly;
                    if (termDateOnly <= DateOnly.FromDateTime(DateTime.UtcNow))
                    {
                        comp.IsActive = false;
                    }
                    _compensationRepository.Update(comp);
                }
            }
        }

        // Record in lifecycle change history
        var lifecycleChange = new EmploymentLifecycleChange
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            StaffMemberId = contract.StaffMemberId,
            ChangeType = "ContractTerminated",
            EffectiveDate = req.TerminationDate.Date,
            Reason = req.Reason.Trim(),
            PreviousSummary =
                $"Active Contract: {contract.ContractNumber} ({contract.ContractType})",
            NewSummary =
                $"Terminated Contract: {contract.ContractNumber}, End Date: {req.TerminationDate:yyyy-MM-dd}, Reason: {req.Reason.Trim()}",
        };
        await _lifecycleRepository.AddAsync(lifecycleChange, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
