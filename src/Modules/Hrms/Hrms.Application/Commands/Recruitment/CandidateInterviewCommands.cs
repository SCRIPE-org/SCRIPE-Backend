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
//  Schedule Interview
// ═══════════════════════════════════════════════════════════════════════════

public sealed record ScheduleCandidateInterviewCommand(
    string CandidateId,
    InterviewType InterviewType,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    string? InterviewerStaffMemberId = null,
    string? InterviewerName = null,
    string? LocationOrLink = null,
    string? Notes = null
) : ICommand<CandidateInterviewResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class ScheduleCandidateInterviewCommandValidator
    : AbstractValidator<ScheduleCandidateInterviewCommand>
{
    public ScheduleCandidateInterviewCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.InterviewType).IsInEnum().WithMessage("Invalid interview type.");
        RuleFor(x => x.ScheduledEndUtc)
            .GreaterThan(x => x.ScheduledStartUtc)
            .WithMessage("Interview end time must be after start time.");
        RuleFor(x => x)
            .Must(x =>
                !string.IsNullOrWhiteSpace(x.InterviewerStaffMemberId)
                || !string.IsNullOrWhiteSpace(x.InterviewerName)
            )
            .WithMessage("Either an interviewer staff member or interviewer name is required.");
        RuleFor(x => x.InterviewerName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.InterviewerName));
        RuleFor(x => x.LocationOrLink)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.LocationOrLink));
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class ScheduleCandidateInterviewCommandHandler
    : IRequestHandler<ScheduleCandidateInterviewCommand, Result<CandidateInterviewResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IStaffMemberRepository _staffMemberRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ScheduleCandidateInterviewCommandHandler(
        ICandidateRepository candidateRepository,
        IStaffMemberRepository staffMemberRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _staffMemberRepository = staffMemberRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CandidateInterviewResponse>> Handle(
        ScheduleCandidateInterviewCommand request,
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
                "Operational branch scope denies scheduling interviews for this candidate."
            );
        }

        if (candidate!.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Cannot schedule an interview for a candidate that has already been converted to an employee."
            );
        }

        if (candidate.Status is CandidateStatus.Rejected or CandidateStatus.Withdrawn)
        {
            return Error.Validation(
                "InvalidStatus",
                $"Cannot schedule an interview when candidate status is '{candidate.Status}'."
            );
        }

        if (request.ScheduledEndUtc <= request.ScheduledStartUtc)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Interview end time must be after start time."
            );
        }

        Guid? interviewerStaffId = null;
        var interviewerName = request.InterviewerName?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(request.InterviewerStaffMemberId))
        {
            var decStaffId = _idEncryption.TryDecrypt(request.InterviewerStaffMemberId);
            if (decStaffId is null || decStaffId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
                );
            }

            var interviewer = await _staffMemberRepository.GetByIdAsync(decStaffId.Value, ct);
            if (
                interviewer == null
                || interviewer.IsDeleted
                || interviewer.TenantId != candidate.TenantId
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "Interviewer staff member not found in tenant."
                );
            }

            interviewerStaffId = interviewer.Id;
            if (string.IsNullOrWhiteSpace(interviewerName))
            {
                interviewerName = interviewer.DisplayName;
            }
        }

        if (string.IsNullOrWhiteSpace(interviewerName))
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "Interviewer name is required.");
        }

        var existingInterviews = await _candidateRepository.GetInterviewsByCandidateIdAsync(
            candidate.Id,
            ct
        );
        var nextRound =
            existingInterviews.Count == 0 ? 1 : existingInterviews.Max(i => i.RoundNumber) + 1;

        var startUtc = DateTime.SpecifyKind(request.ScheduledStartUtc, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.ScheduledEndUtc, DateTimeKind.Utc);

        var interview = new CandidateInterview
        {
            Id = Guid.NewGuid(),
            TenantId = candidate.TenantId,
            CandidateId = candidate.Id,
            RoundNumber = nextRound,
            InterviewType = request.InterviewType,
            ScheduledStartUtc = startUtc,
            ScheduledEndUtc = endUtc,
            InterviewerStaffMemberId = interviewerStaffId,
            InterviewerName = interviewerName,
            LocationOrLink = request.LocationOrLink?.Trim(),
            Status = InterviewStatus.Scheduled,
            Recommendation = InterviewRecommendation.Pending,
            Notes = request.Notes?.Trim(),
        };

        await _candidateRepository.AddInterviewAsync(interview, ct);

        var prevStatus = candidate.Status;
        if (candidate.Status is CandidateStatus.New or CandidateStatus.Screening)
        {
            candidate.Status = CandidateStatus.InterviewScheduled;
            candidate.AdvanceRowVersion();
        }

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "InterviewScheduled",
                PreviousStatus = prevStatus,
                NewStatus = candidate.Status,
                Summary =
                    $"Round {nextRound} ({request.InterviewType}) interview scheduled with {interviewerName}.",
                Details = request.LocationOrLink?.Trim(),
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
