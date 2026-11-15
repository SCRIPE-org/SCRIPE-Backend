using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Domain.Entities;
using Academy.Domain.Policies;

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
    private readonly IAcademySportsContract _sportsContract;
    private readonly IPartyKernelContract _partyContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public RegisterChildAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        IPartyKernelContract partyContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _partyContract = partyContract;
        _numberGenerator = numberGenerator;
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

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - request.DateOfBirth.Year;
        if (request.DateOfBirth > today.AddYears(-age)) age--;
        if (age >= 18)
        {
            return Result.Failure<AthleteDto>(Error.Validation("DateOfBirth", "Child athlete must be under 18 years of age. For athletes 18 and older, register as an adult athlete."));
        }

        // 1. Resolve or create genuine canonical child Party in PartyKernel
        var childPartyResult = await _partyContract.GetOrCreatePersonPartyAsync(
            tenantId,
            $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}",
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: true,
            phone: null,
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!childPartyResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(childPartyResult.Error);
        }

        var childPartyId = childPartyResult.Value;

        // 2. Resolve or create genuine canonical guardian Party in PartyKernel
        var guardianPartyResult = await _partyContract.GetOrCreatePersonPartyAsync(
            tenantId,
            request.GuardianName.Trim(),
            givenName: null,
            familyName: null,
            dateOfBirth: null,
            isMinor: false,
            phone: request.GuardianPhone.Trim(),
            idempotencyKey: $"guardian_{request.GuardianPhone.Trim()}",
            ct: ct
        );

        if (!guardianPartyResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(guardianPartyResult.Error);
        }

        var guardianPartyId = guardianPartyResult.Value;

        // 3. Establish genuine canonical Guardian relationship in PartyKernel
        await _partyContract.EnsureGuardianRelationshipAsync(tenantId, guardianPartyId, childPartyId, ct);

        // 4. Resolve or create sovereign AthleteProfile in SportsCore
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

        // Generate tenant-scoped human-readable MembershipNumber atomically
        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = Guid.NewGuid().ToString("N");

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = childPartyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = guardianPartyId,
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = null, // Minors use guardian phone
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AcademyAgePolicy.ExactAge(request.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)) < 18,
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
            athlete.MembershipNumber,
            null,
            athlete.QrCodeToken,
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
    string PhoneNumber,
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
    private readonly IAcademySportsContract _sportsContract;
    private readonly IPartyKernelContract _partyContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;

    public RegisterAdultAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        IPartyKernelContract partyContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _partyContract = partyContract;
        _numberGenerator = numberGenerator;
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

        if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 7)
        {
            return Result.Failure<AthleteDto>(Error.Validation("PhoneNumber", "Contact phone number is required and must be valid for adult athletes."));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - request.DateOfBirth.Year;
        if (request.DateOfBirth > today.AddYears(-age)) age--;
        if (age < 18)
        {
            return Result.Failure<AthleteDto>(Error.Validation("DateOfBirth", "Adult athlete must be at least 18 years of age. For athletes under 18, use child registration with a legal guardian."));
        }

        // 1. Resolve or create genuine canonical adult Party in PartyKernel
        var partyResult = await _partyContract.GetOrCreatePersonPartyAsync(
            tenantId,
            $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}",
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: false,
            phone: request.PhoneNumber.Trim(),
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!partyResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(partyResult.Error);
        }

        var partyId = partyResult.Value;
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

        // Generate tenant-scoped human-readable MembershipNumber atomically
        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = Guid.NewGuid().ToString("N");

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = null, // No guardian required for self-paying adult
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = request.PhoneNumber.Trim(),
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AcademyAgePolicy.ExactAge(request.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)) < 18,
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
            athlete.MembershipNumber,
            athlete.PhoneNumber,
            athlete.QrCodeToken,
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
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public AddAthleteSportParticipationCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademySportsContract sportsContract,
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

        // Prevent duplicate active sport participation
        var existingParticipations = await _sportsContract.GetAthleteParticipationsAsync(athlete.AthleteProfileId, athlete.TenantId, ct);
        if (existingParticipations.Any(p => p.SportId == request.SportId && p.IsActive))
        {
            return Result.Failure<AthleteSportParticipationDto>(Error.Conflict("Athlete is already actively participating in this sport."));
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
    private readonly IAcademySportsContract _sportsContract;
    private readonly IPartyKernelContract _partyContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;

    public LinkSiblingAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        IPartyKernelContract partyContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser)
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _partyContract = partyContract;
        _numberGenerator = numberGenerator;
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

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - request.DateOfBirth.Year;
        if (request.DateOfBirth > today.AddYears(-age)) age--;
        if (age >= 18)
        {
            return Result.Failure<AthleteDto>(Error.Validation("DateOfBirth", "Child athlete must be under 18 years of age. For athletes 18 and older, register as an adult athlete."));
        }

        // 1. Verify existing guardian Party in PartyKernel
        var guardianPerson = await _partyContract.GetPersonByPartyIdAsync(tenantId, request.GuardianPartyId, ct);
        if (!guardianPerson.IsSuccess)
        {
            return Result.Failure<AthleteDto>(Error.NotFound("Guardian party was not found in PartyKernel."));
        }

        // 2. Create canonical child Party in PartyKernel
        var childPartyResult = await _partyContract.GetOrCreatePersonPartyAsync(
            tenantId,
            $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}",
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: true,
            phone: null,
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!childPartyResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(childPartyResult.Error);
        }

        var childPartyId = childPartyResult.Value;

        // 3. Link guardian relationship in PartyKernel
        await _partyContract.EnsureGuardianRelationshipAsync(tenantId, request.GuardianPartyId, childPartyId, ct);

        // 4. Resolve or create sovereign AthleteProfile in SportsCore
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

        // Generate tenant-scoped human-readable MembershipNumber atomically
        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = Guid.NewGuid().ToString("N");

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = childPartyId,
            AthleteProfileId = profile.Id,
            GuardianPartyId = request.GuardianPartyId,
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = null, // Minors use guardian phone
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AcademyAgePolicy.ExactAge(request.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)) < 18,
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
            athlete.MembershipNumber,
            null,
            athlete.QrCodeToken,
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
