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

    public ScheduleCandidateInterviewCommandHandler(
        ICandidateRepository candidateRepository,
        IStaffMemberRepository staffMemberRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _staffMemberRepository = staffMemberRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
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

// ═══════════════════════════════════════════════════════════════════════════
//  Reschedule Interview
// ═══════════════════════════════════════════════════════════════════════════

public sealed record RescheduleCandidateInterviewCommand(
    string CandidateId,
    string InterviewId,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    string? LocationOrLink = null,
    string? Notes = null,
    string? Reason = null
) : ICommand<CandidateInterviewResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class RescheduleCandidateInterviewCommandValidator
    : AbstractValidator<RescheduleCandidateInterviewCommand>
{
    public RescheduleCandidateInterviewCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.InterviewId).NotEmpty().WithMessage("Interview ID is required.");
        RuleFor(x => x.ScheduledEndUtc)
            .GreaterThan(x => x.ScheduledStartUtc)
            .WithMessage("Interview end time must be after start time.");
        RuleFor(x => x.LocationOrLink)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.LocationOrLink));
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
        RuleFor(x => x.Reason).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}

public sealed class RescheduleCandidateInterviewCommandHandler
    : IRequestHandler<RescheduleCandidateInterviewCommand, Result<CandidateInterviewResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public RescheduleCandidateInterviewCommandHandler(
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

    public async Task<Result<CandidateInterviewResponse>> Handle(
        RescheduleCandidateInterviewCommand request,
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

        var interview = await _candidateRepository.GetInterviewByIdAsync(interviewId.Value, ct);
        if (interview == null || interview.IsDeleted || interview.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Interview not found.");
        }

        if (interview.Status is InterviewStatus.Completed or InterviewStatus.Cancelled)
        {
            return Error.Validation(
                "InvalidInterviewStatus",
                $"Cannot reschedule an interview in '{interview.Status}' status."
            );
        }

        if (request.ScheduledEndUtc <= request.ScheduledStartUtc)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Interview end time must be after start time."
            );
        }

        var rescheduleReason = !string.IsNullOrWhiteSpace(request.Reason)
            ? request.Reason.Trim()
            : request.Notes?.Trim();

        interview.RescheduledFromUtc = interview.ScheduledStartUtc;
        interview.ScheduledStartUtc = DateTime.SpecifyKind(
            request.ScheduledStartUtc,
            DateTimeKind.Utc
        );
        interview.ScheduledEndUtc = DateTime.SpecifyKind(request.ScheduledEndUtc, DateTimeKind.Utc);
        interview.RescheduleReason = rescheduleReason;
        if (!string.IsNullOrWhiteSpace(request.LocationOrLink))
        {
            interview.LocationOrLink = request.LocationOrLink.Trim();
        }
        // Preserve separate interview notes when an explicit Reason is supplied; only update Notes
        // if explicit Notes were passed separately from Reason (or legacy caller sent only Notes).
        if (
            !string.IsNullOrWhiteSpace(request.Notes)
            && (
                string.IsNullOrWhiteSpace(request.Reason)
                || !string.Equals(
                    request.Notes.Trim(),
                    request.Reason.Trim(),
                    StringComparison.Ordinal
                )
            )
        )
        {
            interview.Notes = request.Notes.Trim();
        }
        interview.Status = InterviewStatus.Rescheduled;

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "InterviewRescheduled",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary =
                    $"Round {interview.RoundNumber} ({interview.InterviewType}) rescheduled from {interview.RescheduledFromUtc:u} to {interview.ScheduledStartUtc:u}.",
                Details = rescheduleReason,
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

    public CancelCandidateInterviewCommandHandler(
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

        var interview = await _candidateRepository.GetInterviewByIdAsync(interviewId.Value, ct);
        if (interview == null || interview.IsDeleted || interview.CandidateId != candidate.Id)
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

// ═══════════════════════════════════════════════════════════════════════════
//  Evaluate Interview
// ═══════════════════════════════════════════════════════════════════════════

public sealed record EvaluateCandidateInterviewCommand(
    string CandidateId,
    string InterviewId,
    int Score,
    InterviewRecommendation Recommendation,
    string? EvaluationSummary = null,
    string? Notes = null
) : ICommand<CandidateInterviewResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class EvaluateCandidateInterviewCommandValidator
    : AbstractValidator<EvaluateCandidateInterviewCommand>
{
    public EvaluateCandidateInterviewCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.InterviewId).NotEmpty().WithMessage("Interview ID is required.");
        RuleFor(x => x.Score)
            .InclusiveBetween(0, 100)
            .WithMessage("Score must be between 0 and 100.");
        RuleFor(x => x.Recommendation).IsInEnum().WithMessage("Invalid interview recommendation.");
        RuleFor(x => x.EvaluationSummary)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrWhiteSpace(x.EvaluationSummary));
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class EvaluateCandidateInterviewCommandHandler
    : IRequestHandler<EvaluateCandidateInterviewCommand, Result<CandidateInterviewResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public EvaluateCandidateInterviewCommandHandler(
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

    public async Task<Result<CandidateInterviewResponse>> Handle(
        EvaluateCandidateInterviewCommand request,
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

        var interview = await _candidateRepository.GetInterviewByIdAsync(interviewId.Value, ct);
        if (interview == null || interview.IsDeleted || interview.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Interview not found.");
        }

        if (interview.Status == InterviewStatus.Cancelled)
        {
            return Error.Validation(
                "InvalidInterviewStatus",
                "Cannot evaluate a cancelled interview."
            );
        }

        interview.Score = request.Score;
        interview.Recommendation = request.Recommendation;
        interview.EvaluationSummary = request.EvaluationSummary?.Trim();
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            interview.Notes = request.Notes.Trim();
        }
        interview.Status = InterviewStatus.Completed;

        var existingInterviews = await _candidateRepository.GetInterviewsByCandidateIdAsync(
            candidate.Id,
            ct
        );
        var hasOpenRounds = existingInterviews.Any(i =>
            i.Id != interview.Id
            && (i.Status == InterviewStatus.Scheduled || i.Status == InterviewStatus.Rescheduled)
        );

        var prevStatus = candidate.Status;
        if (!hasOpenRounds && candidate.Status == CandidateStatus.InterviewScheduled)
        {
            candidate.Status = CandidateStatus.Interviewed;
            candidate.AdvanceRowVersion();
        }

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "InterviewEvaluated",
                PreviousStatus = prevStatus,
                NewStatus = candidate.Status,
                Summary =
                    $"Round {interview.RoundNumber} ({interview.InterviewType}) evaluated: {request.Recommendation} (Score: {request.Score}/100).",
                Details = interview.EvaluationSummary,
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
