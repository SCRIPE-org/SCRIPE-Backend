using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

public sealed record GetTrialsQuery(
    Guid? OfferingId = null,
    Guid? AthleteId = null,
    string? Status = null
) : IRequest<Result<IReadOnlyList<TrialDto>>>;

public sealed class GetTrialsQueryHandler : IRequestHandler<GetTrialsQuery, Result<IReadOnlyList<TrialDto>>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetTrialsQueryHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<TrialDto>>> Handle(GetTrialsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<TrialDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var trials = await _trialRepository.FindAsync(t => t.TenantId == tenantId, ct);

        if (request.OfferingId.HasValue)
        {
            trials = trials.Where(t => t.OfferingId == request.OfferingId.Value).ToList();
        }

        if (request.AthleteId.HasValue)
        {
            trials = trials.Where(t => t.AthleteId == request.AthleteId.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<TrialStatus>(request.Status, true, out var status))
        {
            trials = trials.Where(t => t.Status == status).ToList();
        }

        var athletes = (await _athleteRepository.FindAsync(a => a.TenantId == tenantId, ct))
            .ToDictionary(a => a.Id);
        var offerings = (await _offeringRepository.FindAsync(o => o.TenantId == tenantId, ct))
            .ToDictionary(o => o.Id);

        var list = trials.Select(t =>
        {
            athletes.TryGetValue(t.AthleteId, out var athlete);
            offerings.TryGetValue(t.OfferingId, out var offering);

            return new TrialDto(
                t.Id,
                t.AthleteId,
                athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
                athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
                t.OfferingId,
                offering?.NameEn,
                offering?.NameAr,
                t.ScheduledDate,
                t.ScheduledTime,
                t.Status.ToString(),
                t.EvaluatingCoachId,
                t.TechnicalRecommendation,
                t.RecommendedLevel?.ToString(),
                t.TechnicalScore,
                t.TechnicalNotes,
                t.EvaluatedAt,
                t.AdminDecisionNotes,
                t.DecidedBy,
                t.DecidedAt
            );
        }).ToList();

        IReadOnlyList<TrialDto> dtos = list;
        return Result<IReadOnlyList<TrialDto>>.Success(dtos);
    }
}

public sealed record GetTrialByIdQuery(Guid TrialId) : IRequest<Result<TrialDto>>;

public sealed class GetTrialByIdQueryHandler : IRequestHandler<GetTrialByIdQuery, Result<TrialDto>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetTrialByIdQueryHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<TrialDto>> Handle(GetTrialByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<TrialDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var trial = await _trialRepository.GetByIdAsync(request.TrialId, ct);
        if (trial == null || trial.TenantId != tenantId)
        {
            return Result.Failure<TrialDto>(Error.NotFound("Trial not found."));
        }

        var athlete = await _athleteRepository.GetByIdAsync(trial.AthleteId, ct);
        var offering = await _offeringRepository.GetByIdAsync(trial.OfferingId, ct);

        var dto = new TrialDto(
            trial.Id,
            trial.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            trial.OfferingId,
            offering?.NameEn,
            offering?.NameAr,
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
            trial.DecidedAt
        );

        return Result<TrialDto>.Success(dto);
    }
}
