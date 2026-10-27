using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Domain.Entities;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;

namespace Academy.Application.Commands;

public sealed record RegisterChildAthleteCommand(
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    bool GuardianConsentSigned,
    Guid? InitialSportId = null,
    Guid? InitialDisciplineId = null,
    string InitialSkillLevel = "Beginner"
) : IRequest<Result<AthleteDto>>;

public sealed class RegisterChildAthleteCommandHandler : IRequestHandler<RegisterChildAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public RegisterChildAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<AthleteDto>> Handle(RegisterChildAthleteCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        if (string.IsNullOrWhiteSpace(request.FirstNameEn) || string.IsNullOrWhiteSpace(request.LastNameEn))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameEn", "English full name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.FirstNameAr) || string.IsNullOrWhiteSpace(request.LastNameAr))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameAr", "Arabic full name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.GuardianName) || string.IsNullOrWhiteSpace(request.GuardianPhone))
        {
            return Result.Failure<AthleteDto>(Error.Validation("Guardian", "Guardian name and phone are required for minors."));
        }

        if (!request.GuardianConsentSigned)
        {
            return Result.Failure<AthleteDto>(Error.Validation("Consent", "Guardian consent is required for child enrollment."));
        }

        // Generate sovereign Party IDs
        var childPartyId = Guid.NewGuid();
        var guardianPartyId = Guid.NewGuid();

        // Resolve or create sovereign AthleteProfile in SportsCore
        var profile = await _sportsContract.GetOrCreateAthleteProfileAsync(tenantId, childPartyId, ct);

        // Add initial sport participation if provided
        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var part = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                DateOnly.FromDateTime(DateTime.UtcNow),
                ct
            );
            participations.Add(part);
        }

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = childPartyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = guardianPartyId,
            PrimaryBranchId = request.PrimaryBranchId,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = true,
            NationalId = request.NationalId?.Trim(),
            GuardianName = request.GuardianName.Trim(),
            GuardianPhone = request.GuardianPhone.Trim(),
            GuardianRelationship = request.GuardianRelationship.Trim(),
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = request.EmergencyContactPhone?.Trim(),
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = request.GuardianConsentSigned,
            IntakeDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Active"
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Apply YouthSafeguardingPolicy FLS projection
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
            athlete.IsMinor,
            sanitized.NationalId,
            sanitized.GuardianName,
            sanitized.GuardianPhone,
            athlete.GuardianRelationship,
            athlete.EmergencyContactName,
            athlete.EmergencyContactPhone,
            athlete.MedicalClearanceSigned,
            sanitized.MedicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );

        return Result<AthleteDto>.Success(dto);
    }
}

public sealed record RegisterAdultAthleteCommand(
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    Guid? InitialSportId = null,
    Guid? InitialDisciplineId = null,
    string InitialSkillLevel = "Beginner"
) : IRequest<Result<AthleteDto>>;

public sealed class RegisterAdultAthleteCommandHandler : IRequestHandler<RegisterAdultAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public RegisterAdultAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<AthleteDto>> Handle(RegisterAdultAthleteCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        if (string.IsNullOrWhiteSpace(request.FirstNameEn) || string.IsNullOrWhiteSpace(request.LastNameEn))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameEn", "English full name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.FirstNameAr) || string.IsNullOrWhiteSpace(request.LastNameAr))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameAr", "Arabic full name is required."));
        }

        var partyId = Guid.NewGuid();
        var profile = await _sportsContract.GetOrCreateAthleteProfileAsync(tenantId, partyId, ct);

        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var part = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                DateOnly.FromDateTime(DateTime.UtcNow),
                ct
            );
            participations.Add(part);
        }

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = null, // No guardian required for self-paying adult
            PrimaryBranchId = request.PrimaryBranchId,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = false,
            NationalId = request.NationalId?.Trim(),
            GuardianName = null,
            GuardianPhone = null,
            GuardianRelationship = null,
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = request.EmergencyContactPhone?.Trim(),
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = false,
            IntakeDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Active"
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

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
            athlete.IsMinor,
            athlete.NationalId,
            null,
            null,
            null,
            athlete.EmergencyContactName,
            athlete.EmergencyContactPhone,
            athlete.MedicalClearanceSigned,
            athlete.MedicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );

        return Result<AthleteDto>.Success(dto);
    }
}

public sealed record AddAthleteSportParticipationCommand(
    Guid AthleteId,
    Guid SportId,
    Guid? DisciplineId,
    string SkillLevel
) : IRequest<Result<AthleteSportParticipationDto>>;

public sealed class AddAthleteSportParticipationCommandHandler : IRequestHandler<AddAthleteSportParticipationCommand, Result<AthleteSportParticipationDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public AddAthleteSportParticipationCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<AthleteSportParticipationDto>> Handle(AddAthleteSportParticipationCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteSportParticipationDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null)
        {
            return Result.Failure<AthleteSportParticipationDto>(Error.NotFound("Athlete not found."));
        }

        var part = await _sportsContract.AddSportParticipationAsync(
            _currentUser.TenantId.Value,
            athlete.AthleteProfileId,
            request.SportId,
            request.DisciplineId,
            request.SkillLevel,
            DateOnly.FromDateTime(DateTime.UtcNow),
            ct
        );

        return Result<AthleteSportParticipationDto>.Success(part);
    }
}

public sealed record LinkSiblingAthleteCommand(
    Guid GuardianPartyId,
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    bool GuardianConsentSigned,
    Guid? InitialSportId = null,
    Guid? InitialDisciplineId = null,
    string InitialSkillLevel = "Beginner"
) : IRequest<Result<AthleteDto>>;

public sealed class LinkSiblingAthleteCommandHandler : IRequestHandler<LinkSiblingAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public LinkSiblingAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<AthleteDto>> Handle(LinkSiblingAthleteCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        if (string.IsNullOrWhiteSpace(request.FirstNameEn) || string.IsNullOrWhiteSpace(request.LastNameEn))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameEn", "English full name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.FirstNameAr) || string.IsNullOrWhiteSpace(request.LastNameAr))
        {
            return Result.Failure<AthleteDto>(Error.Validation("NameAr", "Arabic full name is required."));
        }

        if (!request.GuardianConsentSigned)
        {
            return Result.Failure<AthleteDto>(Error.Validation("Consent", "Guardian consent is required for sibling registration."));
        }

        var childPartyId = Guid.NewGuid();
        var profile = await _sportsContract.GetOrCreateAthleteProfileAsync(tenantId, childPartyId, ct);

        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var part = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                DateOnly.FromDateTime(DateTime.UtcNow),
                ct
            );
            participations.Add(part);
        }

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = childPartyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = request.GuardianPartyId,
            PrimaryBranchId = request.PrimaryBranchId,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = true,
            NationalId = request.NationalId?.Trim(),
            GuardianName = request.GuardianName.Trim(),
            GuardianPhone = request.GuardianPhone.Trim(),
            GuardianRelationship = request.GuardianRelationship.Trim(),
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = request.EmergencyContactPhone?.Trim(),
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = request.GuardianConsentSigned,
            IntakeDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Active"
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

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
            athlete.IsMinor,
            sanitized.NationalId,
            sanitized.GuardianName,
            sanitized.GuardianPhone,
            athlete.GuardianRelationship,
            athlete.EmergencyContactName,
            athlete.EmergencyContactPhone,
            athlete.MedicalClearanceSigned,
            sanitized.MedicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );

        return Result<AthleteDto>.Success(dto);
    }
}
