using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

public sealed record GetAthletesQuery(
    Guid? BranchId = null,
    Guid? SportId = null,
    string? Search = null
) : IRequest<Result<IReadOnlyList<AthleteDto>>>;

public sealed class GetAthletesQueryHandler : IRequestHandler<GetAthletesQuery, Result<IReadOnlyList<AthleteDto>>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyEnrollment>? _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering>? _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;

    public GetAthletesQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademySportsContract sportsContract,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyEnrollment>? enrollmentRepository = null,
        IAcademyRepository<ProgramOffering>? offeringRepository = null,
        IAcademyRepository<AcademyProgram>? programRepository = null)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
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
                a.MembershipNumber.ToLowerInvariant().Contains(search) ||
                (a.GuardianPhone != null && a.GuardianPhone.Contains(search)) ||
                (a.PhoneNumber != null && a.PhoneNumber.Contains(search))
            ).ToList();
        }

        var result = new List<AthleteDto>();

        foreach (var athlete in athletes)
        {
            var participations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, athlete.TenantId, ct);

            // Self-healing fallback: if 0 participations, check active enrollments and sync sport (DEF-002)
            if (!participations.Any() && _enrollmentRepository != null && _offeringRepository != null && _programRepository != null)
            {
                var activeEnrollments = await _enrollmentRepository.FindAsync(
                    e => e.TenantId == tenantId && e.AthleteId == athlete.Id && e.Status == EnrollmentStatus.Active, ct);
                if (activeEnrollments.Any())
                {
                    var synthesized = new List<AthleteSportParticipationDto>();
                    foreach (var en in activeEnrollments)
                    {
                        var off = await _offeringRepository.GetByIdAsync(en.OfferingId, ct);
                        if (off != null)
                        {
                            var prg = await _programRepository.GetByIdAsync(off.ProgramId, ct);
                            if (prg != null && prg.SportId != Guid.Empty && !synthesized.Any(s => s.SportId == prg.SportId))
                            {
                                try
                                {
                                    var created = await _sportsContract.AddSportParticipationAsync(
                                        tenantId, athlete.AthleteProfileId, prg.SportId, null, "Active Enrolled", en.EnrollmentDate, ct);
                                    synthesized.Add(created);
                                }
                                catch
                                {
                                    // non-blocking
                                }
                            }
                        }
                    }
                    if (synthesized.Any())
                    {
                        participations = synthesized;
                    }
                }
            }

            // Read-time deduplication by SportId (highest level) (DEF-002)
            participations = participations
                .GroupBy(p => p.SportId)
                .Select(g => g.First())
                .ToList();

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
                athlete.MembershipNumber,
                isMinor ? null : athlete.PhoneNumber,
                athlete.QrCodeToken,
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
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyEnrollment>? _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering>? _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;

    public GetAthleteByIdQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademySportsContract sportsContract,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyEnrollment>? enrollmentRepository = null,
        IAcademyRepository<ProgramOffering>? offeringRepository = null,
        IAcademyRepository<AcademyProgram>? programRepository = null)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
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

        var participations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, athlete.TenantId, ct);

        // Self-healing fallback: if 0 participations, check active enrollments and sync sport (DEF-002)
        if (!participations.Any() && _enrollmentRepository != null && _offeringRepository != null && _programRepository != null)
        {
            var activeEnrollments = await _enrollmentRepository.FindAsync(
                e => e.TenantId == tenantId && e.AthleteId == athlete.Id && e.Status == EnrollmentStatus.Active, ct);
            if (activeEnrollments.Any())
            {
                var synthesized = new List<AthleteSportParticipationDto>();
                foreach (var en in activeEnrollments)
                {
                    var off = await _offeringRepository.GetByIdAsync(en.OfferingId, ct);
                    if (off != null)
                    {
                        var prg = await _programRepository.GetByIdAsync(off.ProgramId, ct);
                        if (prg != null && prg.SportId != Guid.Empty && !synthesized.Any(s => s.SportId == prg.SportId))
                        {
                            try
                            {
                                var created = await _sportsContract.AddSportParticipationAsync(
                                    tenantId, athlete.AthleteProfileId, prg.SportId, null, "Active Enrolled", en.EnrollmentDate, ct);
                                synthesized.Add(created);
                            }
                            catch
                            {
                                // non-blocking
                            }
                        }
                    }
                }
                if (synthesized.Any())
                {
                    participations = synthesized;
                }
            }
        }

        // Read-time deduplication by SportId (highest level) (DEF-002)
        participations = participations
            .GroupBy(p => p.SportId)
            .Select(g => g.First())
            .ToList();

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
            athlete.MembershipNumber,
            isMinor ? null : athlete.PhoneNumber,
            athlete.QrCodeToken,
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

public sealed record GetAthleteCardQuery(string CardToken) : IRequest<Result<AthleteCardDto>>;

public sealed class GetAthleteCardQueryHandler : IRequestHandler<GetAthleteCardQuery, Result<AthleteCardDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademySportsContract _sportsContract;

    public GetAthleteCardQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademySportsContract sportsContract)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
    }

    public async Task<Result<AthleteCardDto>> Handle(GetAthleteCardQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CardToken))
        {
            return Result.Failure<AthleteCardDto>(Error.Validation("CardToken", "Card verification token is required."));
        }

        // Must ignore tenant filters because public scanning occurs anonymously without a tenant session context
        var athlete = _athleteRepository.AsNoTrackingIgnoreFilters()
            .FirstOrDefault(a => a.QrCodeToken == request.CardToken.Trim());

        if (athlete == null)
        {
            return Result.Failure<AthleteCardDto>(Error.NotFound("Digital athlete card not found or invalid token."));
        }

        IReadOnlyList<AthleteSportParticipationDto> participations = Array.Empty<AthleteSportParticipationDto>();
        try
        {
            participations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, athlete.TenantId, ct);
        }
        catch (UnauthorizedAccessException)
        {
            // Anonymous public card scan: SportsCore strict tenant guard prevents cross-tenant leakage.
            // Degrade gracefully with empty participations list while returning valid public non-PII card.
        }

        var sports = participations
            .Where(p => p.IsActive)
            .Select(p => p.DisciplineNameEn != null ? $"{p.SportNameEn} ({p.DisciplineNameEn})" : p.SportNameEn)
            .Distinct()
            .ToList();

        var cardDto = new AthleteCardDto(
            athlete.Id,
            athlete.MembershipNumber,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            "Al-Hilal Academy",
            athlete.PrimaryBranchId.HasValue ? "Main Branch" : null,
            sports,
            athlete.Status,
            athlete.IntakeDate,
            athlete.QrCodeToken ?? request.CardToken
        );

        return Result<AthleteCardDto>.Success(cardDto);
    }
}

public sealed record GetAthleteQrQuery(Guid AthleteId) : IRequest<Result<AthleteQrDto>>;

public sealed class GetAthleteQrQueryHandler : IRequestHandler<GetAthleteQrQuery, Result<AthleteQrDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly IQrCodeGenerator _qrGenerator;
    private readonly ICurrentUser _currentUser;

    public GetAthleteQrQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        IQrCodeGenerator qrGenerator,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _qrGenerator = qrGenerator;
        _currentUser = currentUser;
    }

    public async Task<Result<AthleteQrDto>> Handle(GetAthleteQrQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteQrDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);

        if (athlete == null || athlete.TenantId != tenantId)
        {
            return Result.Failure<AthleteQrDto>(Error.NotFound("Athlete not found."));
        }

        if (string.IsNullOrWhiteSpace(athlete.QrCodeToken))
        {
            athlete.QrCodeToken = Guid.NewGuid().ToString("N");
            _athleteRepository.Update(athlete);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        var cardUrl = $"/academy/card/{athlete.QrCodeToken}";
        var qrCodeDataUri = _qrGenerator.GeneratePngDataUri(cardUrl);

        return Result<AthleteQrDto>.Success(new AthleteQrDto(
            athlete.MembershipNumber,
            athlete.QrCodeToken,
            cardUrl,
            qrCodeDataUri
        ));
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
