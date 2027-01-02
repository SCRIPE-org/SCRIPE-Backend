using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.EmploymentContracts;

/// <summary>
/// Handler for <see cref="RenewEmploymentContractCommand"/> enforcing fail-closed branch scope
/// before superseding and creating employment contracts.
/// </summary>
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
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly ICompensationRecordRepository? _compensationRepository;

    public RenewEmploymentContractCommandHandler(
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

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            prevContract.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var staff = await _staffRepository.GetByIdAsync(prevContract.StaffMemberId, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Associated staff member not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies renewing contracts for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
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

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(
            _currentUser,
            prevContract.TenantId
        );

        // Determine contract number
        var contractNumber = req.ContractNumber?.Trim();
        if (string.IsNullOrWhiteSpace(contractNumber))
        {
            contractNumber = await _contractRepository.GenerateNextContractNumberAsync(
                tenantId,
                ct
            );
        }
        else
        {
            var exists = await _contractRepository.ContractNumberExistsAsync(
                tenantId,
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
            TenantId = tenantId,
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
        await ContractCompensationSyncHelper.SyncFromActiveContractAsync(
            _compensationRepository,
            newContract,
            $"Synced from renewed employment contract {newContract.ContractNumber}",
            ct
        );

        // Record provenance in lifecycle timeline
        var lifecycleChange = new EmploymentLifecycleChange
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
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
