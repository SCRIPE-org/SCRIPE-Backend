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
//  Cancel Interview
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CancelCandidateInterviewCommand(
    string CandidateId,
    string InterviewId,
    string? Reason = null
) : ICommand<CandidateInterviewResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class CancelCandidateInterviewCommandValidator
    : AbstractValidator<CancelCandidateInterviewCommand>
{
    public CancelCandidateInterviewCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.InterviewId).NotEmpty().WithMessage("Interview ID is required.");
        RuleFor(x => x.Reason).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}

public sealed class CancelCandidateInterviewCommandHandler
    : IRequestHandler<CancelCandidateInterviewCommand, Result<CandidateInterviewResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CancelCandidateInterviewCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CandidateInterviewResponse>> Handle(
        CancelCandidateInterviewCommand request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var interviewId = _idEncryption.TryDecrypt(request.InterviewId);
        if (interviewId is null || interviewId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Interview" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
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
                "Operational branch scope denies cancelling interviews for this candidate."
            );
        }

        var interview = await _candidateRepository.GetInterviewByIdAsync(interviewId.Value, ct);
        if (interview == null || interview.IsDeleted || interview.CandidateId != candidate!.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Interview not found.");
        }

        if (interview.Status is InterviewStatus.Completed or InterviewStatus.Cancelled)
        {
            return Error.Validation(
                "InvalidInterviewStatus",
                $"Cannot cancel an interview in '{interview.Status}' status."
            );
        }

        interview.Status = InterviewStatus.Cancelled;
        interview.CancellationReason = request.Reason?.Trim();

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "InterviewCancelled",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary =
                    $"Round {interview.RoundNumber} ({interview.InterviewType}) interview cancelled.",
                Details = interview.CancellationReason,
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return CandidateProjectionHelper.ToInterviewResponse(interview, _idEncryption);
    }
}
