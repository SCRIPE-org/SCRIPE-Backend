using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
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

    public TerminateEmploymentContractCommandHandler(
        IEmploymentContractRepository contractRepository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _contractRepository = contractRepository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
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

        var req = command.Request;
        contract.Status = EmploymentContractStatus.Terminated;
        contract.IsActive = false;
        contract.EndDate = req.TerminationDate.Date;
        _contractRepository.Update(contract);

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
