using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Create Candidate
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CreateCandidateCommand(
    string FullName,
    string? Email = null,
    string? Phone = null,
    string? JobDefinitionId = null,
    string? AppliedJobTitle = null,
    string? JobGradeId = null,
    string? IntendedBranchId = null,
    string? IntendedDepartmentId = null,
    DateTime? ApplicationDate = null,
    string? Source = null,
    string? Notes = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class CreateCandidateCommandValidator : AbstractValidator<CreateCandidateCommand>
{
    public CreateCandidateCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty()
            .WithMessage("Candidate full name is required.")
            .MaximumLength(300)
            .WithMessage("Full name cannot exceed 300 characters.");

        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Invalid email address format.")
            .MaximumLength(320)
            .WithMessage("Email cannot exceed 320 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .Must(CandidateReferenceValidationHelper.IsValidPhone)
            .WithMessage(
                "Invalid phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
            )
            .When(x => !string.IsNullOrEmpty(x.Phone));

        RuleFor(x => x.AppliedJobTitle)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.AppliedJobTitle));

        RuleFor(x => x.Source).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Source));

        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class CreateCandidateCommandHandler
    : IRequestHandler<CreateCandidateCommand, Result<string>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateCandidateCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateCandidateCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var refsResult = await CandidateReferenceValidationHelper.ValidateReferencesAsync(
            tenantId.Value,
            request.IntendedBranchId,
            request.IntendedDepartmentId,
            request.JobDefinitionId,
            request.AppliedJobTitle,
            request.JobGradeId,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            ct
        );

        if (refsResult.IsFailure)
        {
            return refsResult.Error;
        }

        var refs = refsResult.Value;
        var candidateCode = await _candidateRepository.GetNextCandidateCodeAsync(
            tenantId.Value,
            ct
        );
        var nowUtc = DateTime.UtcNow;

        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            CandidateCode = candidateCode,
            FullName = request.FullName.Trim(),
            Email = request.Email?.Trim(),
            Phone = Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                request.Phone
            ),
            JobDefinitionId = refs.JobDefinitionId,
            AppliedJobTitle = refs.ResolvedJobTitle,
            JobGradeId = refs.JobGradeId,
            IntendedBranchId = refs.IntendedBranchId,
            IntendedDepartmentId = refs.IntendedDepartmentId,
            ApplicationDate = (request.ApplicationDate ?? nowUtc.Date).Date,
            Source = request.Source?.Trim(),
            Status = CandidateStatus.New,
            Notes = request.Notes?.Trim(),
        };

        await _candidateRepository.AddAsync(candidate, ct);

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                CandidateId = candidate.Id,
                ActivityType = "Created",
                PreviousStatus = null,
                NewStatus = CandidateStatus.New,
                Summary =
                    $"Candidate {candidate.FullName} ({candidate.CandidateCode}) added to recruitment pipeline.",
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = nowUtc,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(candidate.Id);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Update Candidate
// ═══════════════════════════════════════════════════════════════════════════

public sealed record UpdateCandidateCommand(
    string Id,
    string FullName,
    string? Email = null,
    string? Phone = null,
    string? JobDefinitionId = null,
    string? AppliedJobTitle = null,
    string? JobGradeId = null,
    string? IntendedBranchId = null,
    string? IntendedDepartmentId = null,
    DateTime? ApplicationDate = null,
    string? Source = null,
    string? Notes = null,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class UpdateCandidateCommandValidator : AbstractValidator<UpdateCandidateCommand>
{
    public UpdateCandidateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Candidate ID is required.");

        RuleFor(x => x.FullName)
            .NotEmpty()
            .WithMessage("Candidate full name is required.")
            .MaximumLength(300)
            .WithMessage("Full name cannot exceed 300 characters.");

        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Invalid email address format.")
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .Must(CandidateReferenceValidationHelper.IsValidPhone)
            .WithMessage(
                "Invalid phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
            )
            .When(x => !string.IsNullOrEmpty(x.Phone));

        RuleFor(x => x.AppliedJobTitle)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.AppliedJobTitle));

        RuleFor(x => x.Source).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Source));

        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class UpdateCandidateCommandHandler : IRequestHandler<UpdateCandidateCommand, Result>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateCandidateCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateCandidateCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(id.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (candidate.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Cannot modify candidate profile after conversion to an employee."
            );
        }

        if (
            request.RowVersion is not null
            && (
                candidate.RowVersion is null
                || !candidate.RowVersion.AsSpan().SequenceEqual(request.RowVersion)
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The candidate record was modified by another user. Reload and retry."
            );
        }

        var tenantId = candidate.TenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var refsResult = await CandidateReferenceValidationHelper.ValidateReferencesAsync(
            tenantId.Value,
            request.IntendedBranchId,
            request.IntendedDepartmentId,
            request.JobDefinitionId,
            request.AppliedJobTitle,
            request.JobGradeId,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            ct
        );

        if (refsResult.IsFailure)
        {
            return refsResult.Error;
        }

        var refs = refsResult.Value;

        candidate.FullName = request.FullName.Trim();
        candidate.Email = request.Email?.Trim();
        candidate.Phone =
            Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                request.Phone
            );
        candidate.JobDefinitionId = refs.JobDefinitionId;
        candidate.AppliedJobTitle = refs.ResolvedJobTitle;
        candidate.JobGradeId = refs.JobGradeId;
        candidate.IntendedBranchId = refs.IntendedBranchId;
        candidate.IntendedDepartmentId = refs.IntendedDepartmentId;
        if (request.ApplicationDate.HasValue)
        {
            candidate.ApplicationDate = request.ApplicationDate.Value.Date;
        }
        candidate.Source = request.Source?.Trim();
        candidate.Notes = request.Notes?.Trim();
        candidate.AdvanceRowVersion();

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "ProfileUpdated",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary = $"Candidate profile updated for {candidate.FullName}.",
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Delete Candidate
// ═══════════════════════════════════════════════════════════════════════════

public sealed record DeleteCandidateCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class DeleteCandidateCommandHandler : IRequestHandler<DeleteCandidateCommand, Result>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public DeleteCandidateCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteCandidateCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(id.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (candidate.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Cannot delete a candidate that has already been converted to an employee."
            );
        }

        _candidateRepository.Delete(candidate);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Change Candidate Status
// ═══════════════════════════════════════════════════════════════════════════

public sealed record ChangeCandidateStatusCommand(
    string Id,
    CandidateStatus Status,
    string? DecisionReason = null,
    string? Notes = null
) : ICommand<CandidateResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class ChangeCandidateStatusCommandValidator
    : AbstractValidator<ChangeCandidateStatusCommand>
{
    public ChangeCandidateStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid candidate status.");
        RuleFor(x => x.DecisionReason)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrWhiteSpace(x.DecisionReason));
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class ChangeCandidateStatusCommandHandler
    : IRequestHandler<ChangeCandidateStatusCommand, Result<CandidateResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;
    private readonly IStaffMemberRepository? _staffMemberRepository;

    public ChangeCandidateStatusCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IStaffMemberRepository? staffMemberRepository = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _staffMemberRepository = staffMemberRepository;
    }

    public async Task<Result<CandidateResponse>> Handle(
        ChangeCandidateStatusCommand request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(id.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (candidate.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Cannot change status of a candidate that has already been converted to an employee."
            );
        }

        var previousStatus = candidate.Status;
        if (
            !CandidateReferenceValidationHelper.IsAllowedStatusTransition(
                previousStatus,
                request.Status
            )
        )
        {
            return Error.Validation(
                "InvalidStatusTransition",
                $"Cannot transition candidate from '{previousStatus}' to '{request.Status}'."
            );
        }

        candidate.Status = request.Status;
        if (!string.IsNullOrWhiteSpace(request.DecisionReason))
        {
            candidate.DecisionReason = request.DecisionReason.Trim();
        }
        else if (request.Status == CandidateStatus.Screening)
        {
            candidate.DecisionReason = null;
        }
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            candidate.Notes = request.Notes.Trim();
        }
        candidate.AdvanceRowVersion();

        var isFinalDecision =
            request.Status
            is CandidateStatus.Accepted
                or CandidateStatus.Rejected
                or CandidateStatus.Withdrawn;
        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = isFinalDecision ? "FinalDecision" : "StatusChanged",
                PreviousStatus = previousStatus,
                NewStatus = request.Status,
                Summary = $"Status changed from {previousStatus} to {request.Status}.",
                Details = string.IsNullOrWhiteSpace(request.DecisionReason)
                    ? request.Notes?.Trim()
                    : request.DecisionReason.Trim(),
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        var detailed =
            await _candidateRepository.GetDetailedByIdAsync(candidate.Id, ct) ?? candidate;
        return await CandidateProjectionHelper.BuildDetailResponseAsync(
            detailed,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _staffMemberRepository,
            ct
        );
    }
}
