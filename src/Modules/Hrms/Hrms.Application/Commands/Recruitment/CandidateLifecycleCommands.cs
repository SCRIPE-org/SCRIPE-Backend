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
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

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
        IStaffMemberRepository? staffMemberRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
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
        _scopeResolver = scopeResolver;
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
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                candidate.TenantId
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
                candidate.IntendedBranchId,
                ct,
                candidate.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies modifying this candidate."
            );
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

        var detailed = await _candidateRepository.GetDetailedByIdAsync(candidate.Id, ct)
            ?? candidate;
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
