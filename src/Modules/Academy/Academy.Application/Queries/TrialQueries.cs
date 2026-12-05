using System.Text.Json;
using System.Text.Json.Nodes;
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
using Core.Domain.Utilities;

namespace Academy.Application.Queries;

internal static class TrialDtoMappingHelper
{
    public static string? EncryptRubricBreakdownJson(
        string? rawJson,
        IIdEncryptionService? idEncryption
    )
    {
        if (string.IsNullOrWhiteSpace(rawJson) || idEncryption == null)
        {
            return rawJson;
        }

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (
                node is JsonObject obj
                && obj["sportId"] is JsonValue val
                && val.TryGetValue<string>(out var sportIdStr)
                && Guid.TryParse(sportIdStr, out var sportGuid)
                && sportGuid != Guid.Empty
            )
            {
                obj["sportId"] = idEncryption.Encrypt(sportGuid);
                return obj.ToJsonString();
            }
        }
        catch (JsonException)
        {
            // Keep stored JSON unchanged if legacy malformed payload exists
        }

        return rawJson;
    }
}

public sealed record GetActiveTrialRubricQuery(Guid? SportId = null, string? SportCode = null)
    : IQuery<Result<TrialRubricDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetActiveTrialRubricQueryHandler
    : IRequestHandler<GetActiveTrialRubricQuery, Result<TrialRubricDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IIdEncryptionService _idEncryption;

    public GetActiveTrialRubricQueryHandler(
        ICurrentUser currentUser,
        ISportsCoreContract sportsCoreContract,
        IIdEncryptionService idEncryption
    )
    {
        _currentUser = currentUser;
        _sportsCoreContract = sportsCoreContract;
        _idEncryption = idEncryption;
    }

    public async Task<Result<TrialRubricDto>> Handle(
        GetActiveTrialRubricQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<TrialRubricDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var resolvedSportId = request.SportId;
        var resolvedSportCode = string.IsNullOrWhiteSpace(request.SportCode)
            ? null
            : request.SportCode.Trim();

        if (_sportsCoreContract != null)
        {
            if (resolvedSportId.HasValue)
            {
                var sportResult = await _sportsCoreContract.GetSportByIdAsync(
                    resolvedSportId.Value,
                    ct
                );
                if (sportResult.IsSuccess && sportResult.Value != null)
                {
                    resolvedSportCode ??= sportResult.Value.Code;
                }
            }
            else if (!string.IsNullOrWhiteSpace(resolvedSportCode))
            {
                var activeSports = await _sportsCoreContract.GetActiveSportsAsync(ct);
                if (activeSports.IsSuccess && activeSports.Value != null)
                {
                    var matched = activeSports.Value.FirstOrDefault(s =>
                        string.Equals(s.Code, resolvedSportCode, StringComparison.OrdinalIgnoreCase)
                    );
                    if (matched != null)
                    {
                        resolvedSportId = matched.Id;
                        resolvedSportCode = matched.Code;
                    }
                }
            }
        }

        var criteria = TrialRubricPolicy
            .GetActiveRubricForSport(resolvedSportId, resolvedSportCode)
            .Select(c => new TrialRubricCriterionDto(c.Key, c.LabelEn, c.LabelAr, c.WeightPercent))
            .ToList();

        var encryptedSportId =
            resolvedSportId.HasValue && resolvedSportId.Value != Guid.Empty && _idEncryption != null
                ? _idEncryption.Encrypt(resolvedSportId.Value)
                : null;

        return Result<TrialRubricDto>.Success(
            new TrialRubricDto(
                encryptedSportId,
                resolvedSportCode,
                TrialRubricPolicy.CurrentSchemaVersion,
                criteria
            )
        );
    }
}

public sealed record GetTrialsQuery(
    Guid? OfferingId = null,
    Guid? AthleteId = null,
    string? Status = null,
    Guid? BranchId = null
) : IQuery<Result<IReadOnlyList<TrialDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetTrialsQueryHandler
    : IRequestHandler<GetTrialsQuery, Result<IReadOnlyList<TrialDto>>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IIdEncryptionService _idEncryption;

    public GetTrialsQueryHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsCoreContract,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IIdEncryptionService idEncryption
    )
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _sportsCoreContract = sportsCoreContract;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<TrialDto>>> Handle(
        GetTrialsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<TrialDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<TrialDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<IReadOnlyList<TrialDto>>(
                    Error.Forbidden("Access to trials in this branch is not authorized.")
                );
            }
        }

        var trials = await _trialRepository.FindAsync(
            t => t.TenantId == tenantId && !t.IsDeleted,
            ct
        );

        if (request.OfferingId.HasValue)
        {
            trials = trials.Where(t => t.OfferingId == request.OfferingId.Value).ToList();
        }

        if (request.AthleteId.HasValue)
        {
            trials = trials.Where(t => t.AthleteId == request.AthleteId.Value).ToList();
        }

        if (
            !string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<TrialStatus>(request.Status, true, out var status)
        )
        {
            trials = trials.Where(t => t.Status == status).ToList();
        }

        var athletes = (
            await _athleteRepository.FindAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct)
        ).ToDictionary(a => a.Id);
        var offerings = (
            await _offeringRepository.FindAsync(o => o.TenantId == tenantId && !o.IsDeleted, ct)
        ).ToDictionary(o => o.Id);
        var programs =
            _programRepository != null
                ? (
                    await _programRepository.FindAsync(
                        p => p.TenantId == tenantId && !p.IsDeleted,
                        ct
                    )
                ).ToDictionary(p => p.Id)
                : new Dictionary<Guid, AcademyProgram>();

        var sportsMap = new Dictionary<Guid, SportDto>();
        if (_sportsCoreContract != null)
        {
            var sportsResult = await _sportsCoreContract.GetActiveSportsAsync(ct);
            if (sportsResult.IsSuccess && sportsResult.Value != null)
            {
                sportsMap = sportsResult.Value.ToDictionary(s => s.Id);
            }
        }

        HashSet<Guid>? accessibleBranches = null;
        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
        {
            var distinctBranches = offerings.Values.Select(o => o.BranchId).Distinct().ToList();
            accessibleBranches =
                distinctBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver.GetAccessibleBranchIdsAsync(
                            tenantId,
                            distinctBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
        }

        var isAssignmentRestricted = _assignmentScopeGuard?.IsAssignmentRestricted(
            "academy-trials.view"
        ) ?? false;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var list = new List<TrialDto>();

        foreach (var t in trials)
        {
            athletes.TryGetValue(t.AthleteId, out var athlete);
            if (!offerings.TryGetValue(t.OfferingId, out var offering))
            {
                continue;
            }

            if (accessibleBranches != null && !accessibleBranches.Contains(offering.BranchId))
            {
                continue;
            }

            if (
                isAssignmentRestricted
                && _assignmentScopeGuard != null
                && !await _assignmentScopeGuard.IsAssignedCoachForTrialAsync(tenantId, t.Id, ct)
            )
            {
                continue;
            }

            if (request.BranchId.HasValue && offering.BranchId != request.BranchId.Value)
            {
                continue;
            }

            Guid? sportId = null;
            string? sportCode = null;
            string? sportNameEn = null;
            if (
                programs.TryGetValue(offering.ProgramId, out var program)
                && program.SportId != Guid.Empty
            )
            {
                sportId = program.SportId;
                if (sportsMap.TryGetValue(program.SportId, out var sport))
                {
                    sportCode = sport.Code;
                    sportNameEn = sport.NameEn;
                }
            }

            int? calculatedAge =
                athlete != null ? AgePolicy.ExactAge(athlete.DateOfBirth, today) : null;

            list.Add(
                new TrialDto(
                    t.Id,
                    t.AthleteId,
                    athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
                    athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
                    t.OfferingId,
                    offering.NameEn,
                    offering.NameAr,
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
                    t.DecidedAt,
                    athlete?.DateOfBirth,
                    calculatedAge,
                    athlete?.Gender,
                    sportNameEn,
                    t.OverallScore,
                    TrialDtoMappingHelper.EncryptRubricBreakdownJson(
                        t.RubricBreakdownJson,
                        _idEncryption
                    ),
                    sportId,
                    sportCode
                )
            );
        }

        IReadOnlyList<TrialDto> dtos = list;
        return Result<IReadOnlyList<TrialDto>>.Success(dtos);
    }
}

public sealed record GetTrialByIdQuery(Guid TrialId) : IQuery<Result<TrialDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetTrialByIdQueryHandler : IRequestHandler<GetTrialByIdQuery, Result<TrialDto>>
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IIdEncryptionService _idEncryption;

    public GetTrialByIdQueryHandler(
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsCoreContract,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IIdEncryptionService idEncryption
    )
    {
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _sportsCoreContract = sportsCoreContract;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _idEncryption = idEncryption;
    }

    public async Task<Result<TrialDto>> Handle(GetTrialByIdQuery request, CancellationToken ct)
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
                return Result.Failure<TrialDto>(Error.NotFound("Trial not found."));
            }
        }

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted("academy-trials.view") == true
            && !await _assignmentScopeGuard.IsAssignedCoachForTrialAsync(tenantId, trial.Id, ct)
        )
        {
            return Result.Failure<TrialDto>(Error.NotFound("Trial not found."));
        }

        var athlete = await _athleteRepository.GetByIdAsync(trial.AthleteId, ct);

        Guid? sportId = null;
        string? sportCode = null;
        string? sportNameEn = null;
        if (_programRepository != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            if (program != null && program.SportId != Guid.Empty)
            {
                sportId = program.SportId;
                if (_sportsCoreContract != null)
                {
                    var sportResult = await _sportsCoreContract.GetSportByIdAsync(
                        program.SportId,
                        ct
                    );
                    if (sportResult.IsSuccess && sportResult.Value != null)
                    {
                        sportCode = sportResult.Value.Code;
                        sportNameEn = sportResult.Value.NameEn;
                    }
                }
            }
        }

        int? calculatedAge =
            athlete != null
                ? AgePolicy.ExactAge(athlete.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow))
                : null;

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
            athlete?.DateOfBirth,
            calculatedAge,
            athlete?.Gender,
            sportNameEn,
            trial.OverallScore,
            TrialDtoMappingHelper.EncryptRubricBreakdownJson(
                trial.RubricBreakdownJson,
                _idEncryption
            ),
            sportId,
            sportCode
        );

        return Result<TrialDto>.Success(dto);
    }
}
