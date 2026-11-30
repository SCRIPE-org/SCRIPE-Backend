using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Academy.Application.Commands;

public sealed record RequestTrialCommand(
    Guid AthleteId,
    Guid OfferingId,
    DateOnly ScheduledDate,
    string? ScheduledTime
) : ICommand<TrialDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-trials";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RequestTrialCommandHandler
    : IRequestHandler<RequestTrialCommand, Result<TrialDto>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public RequestTrialCommandHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<TrialDto>> Handle(RequestTrialCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<TrialDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<TrialDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Athlete not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(request.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<TrialDto>(
                    Error.Forbidden("Access to trials in this branch is not authorized.")
                );
            }
        }

        var trial = new AcademyTrial
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteId = request.AthleteId,
            OfferingId = request.OfferingId,
            ScheduledDate = request.ScheduledDate,
            ScheduledTime = request.ScheduledTime,
            Status = TrialStatus.Scheduled,
        };

        await _trialRepository.AddAsync(trial, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new TrialDto(
            trial.Id,
            trial.AthleteId,
            $"{athlete.FirstNameEn} {athlete.LastNameEn}",
            $"{athlete.FirstNameAr} {athlete.LastNameAr}",
            trial.OfferingId,
            offering.NameEn,
            offering.NameAr,
            trial.ScheduledDate,
            trial.ScheduledTime,
            trial.Status.ToString(),
            trial.EvaluatingCoachId,
            trial.TechnicalRecommendation,
            trial.RecommendedLevel?.ToString(),
            trial.TechnicalScore,
            trial.TechnicalNotes,
            trial.EvaluatedAt,
            trial.AdminDecisionNotes,
            trial.DecidedBy,
            trial.DecidedAt,
            null,
            null,
            null,
            null,
            trial.OverallScore,
            trial.RubricBreakdownJson
        );

        return Result<TrialDto>.Success(dto);
    }
}

public sealed record SubmitTrialEvaluationCommand(
    Guid TrialId,
    string TechnicalRecommendation,
    ProgramLevel? RecommendedLevel,
    int? TechnicalScore,
    string? TechnicalNotes,
    IReadOnlyList<RubricCriterionScoreDto>? RubricScores = null
) : ICommand<TrialDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-trials";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SubmitTrialEvaluationCommandHandler
    : IRequestHandler<SubmitTrialEvaluationCommand, Result<TrialDto>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public SubmitTrialEvaluationCommandHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsCoreContract,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _sportsCoreContract = sportsCoreContract;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<TrialDto>> Handle(
        SubmitTrialEvaluationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<TrialDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<TrialDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var trial = await _trialRepository.GetByIdAsync(request.TrialId, ct);
        if (trial == null || trial.TenantId != tenantId || trial.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Trial not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(trial.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<TrialDto>(
                    Error.Forbidden("Access to trials in this branch is not authorized.")
                );
            }
        }

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted("academy-trials.review") == true
            && !await _assignmentScopeGuard.IsAssignedCoachForTrialAsync(tenantId, trial.Id, ct)
        )
        {
            return Result.Failure<TrialDto>(
                Error.Forbidden(
                    "You can only submit evaluations for trials in your assigned groups."
                )
            );
        }

        Guid sportId = TrialRubricPolicy.FootballSportId;
        string? sportCode = null;
        if (_programRepository != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            if (program != null && program.SportId != Guid.Empty)
            {
                sportId = program.SportId;
                if (_sportsCoreContract != null)
                {
                    var sportResult = await _sportsCoreContract.GetSportByIdAsync(sportId, ct);
                    if (sportResult.IsSuccess && sportResult.Value != null)
                    {
                        sportCode = sportResult.Value.Code;
                    }
                }
            }
        }

        if (request.RubricScores != null && request.RubricScores.Count > 0)
        {
            var inputs = request
                .RubricScores.Select(s => new RubricCriterionInput(
                    s.Key,
                    s.LabelEn,
                    s.LabelAr,
                    s.WeightPercent,
                    s.Score
                ))
                .ToList();

            var evalResult = TrialRubricPolicy.Evaluate(sportId, inputs, sportCode);
            if (!evalResult.IsSuccess)
            {
                return Result.Failure<TrialDto>(
                    Error.Validation(evalResult.ErrorCode!, evalResult.ErrorMessage!)
                );
            }

            trial.OverallScore = evalResult.OverallScore;
            trial.RubricBreakdownJson = evalResult.SnapshotJson;
            trial.TechnicalScore = (int)
                Math.Round(evalResult.OverallScore, MidpointRounding.AwayFromZero);
        }
        else
        {
            trial.TechnicalScore = request.TechnicalScore;
            trial.OverallScore = null;
            trial.RubricBreakdownJson = null;
        }

        trial.EvaluatingCoachId = _currentUser.Id;
        trial.TechnicalRecommendation = request.TechnicalRecommendation.Trim();
        trial.RecommendedLevel = request.RecommendedLevel;
        trial.TechnicalNotes = request.TechnicalNotes?.Trim();
        trial.EvaluatedAt = DateTimeOffset.UtcNow;
        trial.Status = TrialStatus.Evaluated;

        _trialRepository.Update(trial);
        await _unitOfWork.SaveChangesAsync(ct);

        var athlete = await _athleteRepository.GetByIdAsync(trial.AthleteId, ct);

        var dto = new TrialDto(
            trial.Id,
            trial.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            trial.OfferingId,
            offering.NameEn,
            offering.NameAr,
            trial.ScheduledDate,
            trial.ScheduledTime,
            trial.Status.ToString(),
            trial.EvaluatingCoachId,
            trial.TechnicalRecommendation,
            trial.RecommendedLevel?.ToString(),
            trial.TechnicalScore,
            trial.TechnicalNotes,
            trial.EvaluatedAt,
            trial.AdminDecisionNotes,
            trial.DecidedBy,
            trial.DecidedAt,
            null,
            null,
            null,
            null,
            trial.OverallScore,
            trial.RubricBreakdownJson,
            sportId,
            sportCode
        );

        return Result<TrialDto>.Success(dto);
    }
}

public sealed record DecideTrialCommand(
    Guid TrialId,
    bool Approved,
    bool Waitlisted,
    string? AdminDecisionNotes
) : ICommand<TrialDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-trials";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DecideTrialCommandHandler
    : IRequestHandler<DecideTrialCommand, Result<TrialDto>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public DecideTrialCommandHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<TrialDto>> Handle(DecideTrialCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<TrialDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<TrialDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var trial = await _trialRepository.GetByIdAsync(request.TrialId, ct);
        if (trial == null || trial.TenantId != tenantId || trial.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Trial not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(trial.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<TrialDto>(
                    Error.Forbidden("Access to trials in this branch is not authorized.")
                );
            }
        }

        if (
            request.Approved
            && (trial.Status != TrialStatus.Evaluated || trial.EvaluatingCoachId == null)
        )
        {
            return Result.Failure<TrialDto>(
                Error.Validation(
                    "EvaluationRequired",
                    "Administrative approval requires a prior technical assessment by an authorized coach."
                )
            );
        }

        if (request.Approved)
        {
            trial.Status = TrialStatus.Accepted;
        }
        else if (request.Waitlisted)
        {
            trial.Status = TrialStatus.Waitlisted;
        }
        else
        {
            trial.Status = TrialStatus.Rejected;
        }

        trial.AdminDecisionNotes = request.AdminDecisionNotes?.Trim();
        trial.DecidedBy = _currentUser.Id;
        trial.DecidedAt = DateTimeOffset.UtcNow;

        _trialRepository.Update(trial);
        await _unitOfWork.SaveChangesAsync(ct);

        var athlete = await _athleteRepository.GetByIdAsync(trial.AthleteId, ct);

        var dto = new TrialDto(
            trial.Id,
            trial.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            trial.OfferingId,
            offering.NameEn,
            offering.NameAr,
            trial.ScheduledDate,
            trial.ScheduledTime,
            trial.Status.ToString(),
            trial.EvaluatingCoachId,
            trial.TechnicalRecommendation,
            trial.RecommendedLevel?.ToString(),
            trial.TechnicalScore,
            trial.TechnicalNotes,
            trial.EvaluatedAt,
            trial.AdminDecisionNotes,
            trial.DecidedBy,
            trial.DecidedAt,
            null,
            null,
            null,
            null,
            trial.OverallScore,
            trial.RubricBreakdownJson
        );

        return Result<TrialDto>.Success(dto);
    }
}
