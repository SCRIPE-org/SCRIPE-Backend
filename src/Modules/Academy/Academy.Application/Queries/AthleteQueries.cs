using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;

namespace Academy.Application.Queries;

public sealed record GetAthletesQuery(
    Guid? BranchId = null,
    Guid? SportId = null,
    string? Search = null
) : IRequest<Result<IReadOnlyList<AthleteDto>>>;

public sealed class GetAthletesQueryHandler : IRequestHandler<GetAthletesQuery, Result<IReadOnlyList<AthleteDto>>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public GetAthletesQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<AthleteDto>>> Handle(GetAthletesQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<AthleteDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        if (request.BranchId.HasValue && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
        {
            return Result.Failure<IReadOnlyList<AthleteDto>>(Error.Forbidden("Access to athletes in this branch is not authorized."));
        }

        var athletes = await _athleteRepository.FindAsync(a => a.TenantId == tenantId, ct);

        if (request.BranchId.HasValue)
        {
            athletes = athletes.Where(a => a.PrimaryBranchId == request.BranchId.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLowerInvariant();
            athletes = athletes.Where(a =>
                a.FirstNameEn.ToLowerInvariant().Contains(search) ||
                a.LastNameEn.ToLowerInvariant().Contains(search) ||
                a.FirstNameAr.ToLowerInvariant().Contains(search) ||
                a.LastNameAr.ToLowerInvariant().Contains(search) ||
                (a.GuardianPhone != null && a.GuardianPhone.Contains(search))
            ).ToList();
        }

        var result = new List<AthleteDto>();

        foreach (var athlete in athletes)
        {
            var participations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, ct);

            if (request.SportId.HasValue && !participations.Any(p => p.SportId == request.SportId.Value))
            {
                continue;
            }

            // Authoritative minor calculation: safeguarding cannot be bypassed if IsMinor is false or corrupted in DB
            var isMinor = athlete.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(athlete.DateOfBirth);

            // Sanitize minor data if minor
            string? nationalId = athlete.NationalId;
            string? guardianName = athlete.GuardianName;
            string? guardianPhone = athlete.GuardianPhone;
            string? medicalNotes = athlete.MedicalNotes;

            if (isMinor)
            {
                var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
                    new YouthAthleteRecord(
                        athlete.Id,
                        $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                        athlete.DateOfBirth,
                        null,
                        "Enrolled",
                        athlete.NationalId,
                        athlete.MedicalNotes,
                        athlete.GuardianName,
                        athlete.GuardianPhone
                    ),
                    _currentUser,
                    tenantId
                );

                nationalId = sanitized.NationalId;
                guardianName = sanitized.GuardianName;
                guardianPhone = sanitized.GuardianPhone;
                medicalNotes = sanitized.MedicalNotes;
            }

            result.Add(new AthleteDto(
                athlete.Id,
                athlete.PartyId,
                athlete.AthleteProfileId,
                athlete.GuardianPartyId,
                athlete.PrimaryBranchId,
                athlete.FirstNameEn,
                athlete.LastNameEn,
                athlete.FirstNameAr,
                athlete.LastNameAr,
                athlete.DateOfBirth,
                athlete.Gender,
                isMinor,
                nationalId,
                guardianName,
                guardianPhone,
                athlete.GuardianRelationship,
                athlete.EmergencyContactName,
                athlete.EmergencyContactPhone,
                athlete.MedicalClearanceSigned,
                medicalNotes,
                athlete.GuardianConsentSigned,
                athlete.IntakeDate,
                athlete.Status,
                participations
            ));
        }

        IReadOnlyList<AthleteDto> dtos = result;
        return Result<IReadOnlyList<AthleteDto>>.Success(dtos);
    }
}

public sealed record GetAthleteByIdQuery(Guid AthleteId) : IRequest<Result<AthleteDto>>;

public sealed class GetAthleteByIdQueryHandler : IRequestHandler<GetAthleteByIdQuery, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public GetAthleteByIdQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<AthleteDto>> Handle(GetAthleteByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);

        if (athlete == null || athlete.TenantId != tenantId)
        {
            return Result.Failure<AthleteDto>(Error.NotFound("Athlete not found."));
        }

        if (athlete.PrimaryBranchId.HasValue && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, athlete.PrimaryBranchId.Value))
        {
            return Result.Failure<AthleteDto>(Error.Forbidden("Access to this athlete's branch is not authorized."));
        }

        var participations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, ct);

        // Authoritative minor calculation: safeguarding cannot be bypassed if IsMinor is false or corrupted in DB
        var isMinor = athlete.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(athlete.DateOfBirth);

        string? nationalId = athlete.NationalId;
        string? guardianName = athlete.GuardianName;
        string? guardianPhone = athlete.GuardianPhone;
        string? medicalNotes = athlete.MedicalNotes;

        if (isMinor)
        {
            var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
                new YouthAthleteRecord(
                    athlete.Id,
                    $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                    athlete.DateOfBirth,
                    null,
                    "Enrolled",
                    athlete.NationalId,
                    athlete.MedicalNotes,
                    athlete.GuardianName,
                    athlete.GuardianPhone
                ),
                _currentUser,
                tenantId
            );

            nationalId = sanitized.NationalId;
            guardianName = sanitized.GuardianName;
            guardianPhone = sanitized.GuardianPhone;
            medicalNotes = sanitized.MedicalNotes;
        }

        var dto = new AthleteDto(
            athlete.Id,
            athlete.PartyId,
            athlete.AthleteProfileId,
            athlete.GuardianPartyId,
            athlete.PrimaryBranchId,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            athlete.DateOfBirth,
            athlete.Gender,
            isMinor,
            nationalId,
            guardianName,
            guardianPhone,
            athlete.GuardianRelationship,
            athlete.EmergencyContactName,
            athlete.EmergencyContactPhone,
            athlete.MedicalClearanceSigned,
            medicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );

        return Result<AthleteDto>.Success(dto);
    }
}

public sealed record SearchGuardiansQuery(string? Query = null) : IRequest<Result<IReadOnlyList<GuardianSummaryDto>>>;

public sealed class SearchGuardiansQueryHandler : IRequestHandler<SearchGuardiansQuery, Result<IReadOnlyList<GuardianSummaryDto>>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ICurrentUser _currentUser;

    public SearchGuardiansQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<GuardianSummaryDto>>> Handle(SearchGuardiansQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<GuardianSummaryDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var athletes = await _athleteRepository.FindAsync(a => a.TenantId == tenantId && a.GuardianPartyId != null, ct);

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim().ToLowerInvariant();
            athletes = athletes.Where(a =>
                (a.GuardianName != null && a.GuardianName.ToLowerInvariant().Contains(q)) ||
                (a.GuardianPhone != null && a.GuardianPhone.Contains(q))
            ).ToList();
        }

        var grouped = athletes
            .GroupBy(a => a.GuardianPartyId!.Value)
            .Select(g =>
            {
                var first = g.First();
                return new GuardianSummaryDto(
                    g.Key,
                    first.GuardianName ?? "Unknown Guardian",
                    first.GuardianPhone ?? string.Empty,
                    first.GuardianRelationship ?? "Guardian",
                    g.Count()
                );
            })
            .ToList();

        IReadOnlyList<GuardianSummaryDto> dtos = grouped;
        return Result<IReadOnlyList<GuardianSummaryDto>>.Success(dtos);
    }
}
