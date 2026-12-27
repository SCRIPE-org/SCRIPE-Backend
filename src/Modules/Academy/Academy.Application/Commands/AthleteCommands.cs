using System.Security.Cryptography;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.Search;
using Core.Application.Security;
using Core.Domain.Utilities;

namespace Academy.Application.Commands;

internal static class AthleteRegistrationHelpers
{
    public static string MintSecureQrToken() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static async Task<Error?> EnsureQuotaAndBranchAsync(
        Guid tenantId,
        Guid? branchId,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver scopeResolver,
        CancellationToken ct
    )
    {
        if (branchId.HasValue && !currentUser.IsSystemProtectedUser)
        {
            if (
                !await scopeResolver.CanAccessBranchAsync(
                    tenantId,
                    branchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to register athletes in this branch is not authorized."
                );
            }
        }

        var maxAthletes = await featureChecker.GetLimitAsync(tenantId, "Academy.MaxAthletes", ct);
        if (maxAthletes >= 0)
        {
            var activeCount = await athleteRepository.CountAsync(
                a => a.TenantId == tenantId && !a.IsDeleted,
                ct
            );
            if (activeCount >= maxAthletes)
            {
                return Error.Conflict(
                    "Academy.MaxAthletesQuotaExceeded",
                    $"Tenant athlete capacity limit ({maxAthletes}) has been reached for the active edition."
                );
            }
        }

        return null;
    }

    public static async Task<Error?> CheckDuplicateCandidateAsync(
        Guid tenantId,
        string fullNameEn,
        DateOnly dateOfBirth,
        string? phoneNumber,
        string? countryCode,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        CancellationToken ct
    )
    {
        if (!MultilingualSearchNormalizer.TryNormalize(fullNameEn, out var queryName))
        {
            return null;
        }

        var existing = await athleteRepository.FindAsync(
            a => a.TenantId == tenantId && !a.IsDeleted && a.DateOfBirth == dateOfBirth,
            ct
        );

        if (existing.Count == 0)
        {
            return null;
        }

        var candidates = new List<ContactDuplicateCandidateInput>(
            Math.Min(existing.Count, ContactDuplicateCandidateScorer.MaximumCandidateCount)
        );
        foreach (
            var candidate in existing.Take(ContactDuplicateCandidateScorer.MaximumCandidateCount)
        )
        {
            var candidateFullName = $"{candidate.FirstNameEn} {candidate.LastNameEn}";
            var hasName = MultilingualSearchNormalizer.TryNormalize(
                candidateFullName,
                out var candidateName
            );
            NormalizedSearchPhone? candidatePhone = null;
            if (
                !string.IsNullOrWhiteSpace(candidate.PhoneNumber)
                && !string.IsNullOrWhiteSpace(countryCode)
            )
            {
                var p = ContactSearchNormalizer.NormalizePhone(candidate.PhoneNumber, countryCode);
                if (p.Status == PhoneSearchNormalizationStatus.RegionScopedDigits)
                    candidatePhone = p;
            }

            candidates.Add(
                new ContactDuplicateCandidateInput(
                    hasName ? candidateName : null,
                    null,
                    candidatePhone
                )
            );
        }

        NormalizedSearchPhone? queryPhone = null;
        if (!string.IsNullOrWhiteSpace(phoneNumber) && !string.IsNullOrWhiteSpace(countryCode))
        {
            var qp = ContactSearchNormalizer.NormalizePhone(phoneNumber, countryCode);
            if (qp.Status == PhoneSearchNormalizationStatus.RegionScopedDigits)
                queryPhone = qp;
        }

        if (
            ContactDuplicateCandidateScorer.TryScore(
                queryName,
                null,
                queryPhone,
                candidates,
                out var matches
            )
            && matches.Any(m =>
                m.Kind
                    is ContactDuplicateMatchKind.ExactName
                        or ContactDuplicateMatchKind.ExactContact
            )
        )
        {
            return Error.Conflict(
                "Athlete.DuplicateCandidate",
                "An active athlete with matching identity details already exists in this tenant."
            );
        }

        return null;
    }

    public static async Task<AthleteDto> ProjectAthleteDtoAsync(
        AcademyAthlete athlete,
        IReadOnlyList<AthleteSportParticipationDto> participations,
        ICurrentUser currentUser,
        Guid tenantId,
        IContextualFieldRestrictionEvaluator safeguardingEvaluator,
        CancellationToken ct
    )
    {
        string? nationalId = athlete.NationalId;
        string? guardianName = athlete.GuardianName;
        string? guardianPhone = athlete.GuardianPhone;
        string? medicalNotes = athlete.MedicalNotes;
        string? emergencyContactName = athlete.EmergencyContactName;
        string? emergencyContactPhone = athlete.EmergencyContactPhone;

        if (athlete.IsMinor)
        {
            IReadOnlyCollection<string>? restrictedFields = null;
            var flsContext = new FieldRestrictionContext(
                "academy-athletes",
                tenantId,
                athlete.Id,
                currentUser.Id
            );
            if (safeguardingEvaluator.CanEvaluate(flsContext))
            {
                restrictedFields = await safeguardingEvaluator.GetRestrictedFieldsAsync(
                    flsContext,
                    ct
                );
            }

            var record = new YouthAthleteRecord(
                athlete.Id,
                $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                athlete.DateOfBirth,
                null,
                "Enrolled",
                athlete.NationalId,
                athlete.MedicalNotes,
                athlete.GuardianName,
                athlete.GuardianPhone,
                athlete.EmergencyContactName,
                athlete.EmergencyContactPhone
            );

            var sanitized = restrictedFields is not null
                ? YouthSafeguardingPolicy.SanitizeForRestrictedFields(record, restrictedFields)
                : YouthSafeguardingPolicy.SanitizeForUser(record, currentUser, tenantId);

            nationalId = sanitized.NationalId;
            guardianName = sanitized.GuardianName;
            guardianPhone = sanitized.GuardianPhone;
            medicalNotes = sanitized.MedicalNotes;
            emergencyContactName = sanitized.EmergencyContactName;
            emergencyContactPhone = sanitized.EmergencyContactPhone;
        }

        return new AthleteDto(
            athlete.Id,
            athlete.ContactId,
            athlete.AthleteProfileId,
            athlete.GuardianContactId,
            athlete.PrimaryBranchId,
            athlete.MembershipNumber,
            athlete.IsMinor ? null : athlete.PhoneNumber,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            athlete.DateOfBirth,
            athlete.Gender,
            athlete.IsMinor,
            nationalId,
            guardianName,
            guardianPhone,
            athlete.GuardianRelationship,
            emergencyContactName,
            emergencyContactPhone,
            athlete.MedicalClearanceSigned,
            medicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );
    }
}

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
) : ICommand<AthleteDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-athletes";
}

public sealed class RegisterChildAthleteCommandHandler
    : IRequestHandler<RegisterChildAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IContactsContract _contactContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IContextualFieldRestrictionEvaluator _safeguardingEvaluator;

    public RegisterChildAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        IContactsContract contactContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver scopeResolver,
        ITenantInfoResolver tenantInfoResolver,
        IContextualFieldRestrictionEvaluator safeguardingEvaluator
    )
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _contactContract = contactContract;
        _numberGenerator = numberGenerator;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _safeguardingEvaluator = safeguardingEvaluator;
    }

    public async Task<Result<AthleteDto>> Handle(
        RegisterChildAthleteCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (
            string.IsNullOrWhiteSpace(request.FirstNameEn)
            || string.IsNullOrWhiteSpace(request.LastNameEn)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameEn", "English full name is required.")
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.FirstNameAr)
            || string.IsNullOrWhiteSpace(request.LastNameAr)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameAr", "Arabic full name is required.")
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.GuardianName)
            || string.IsNullOrWhiteSpace(request.GuardianPhone)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("Guardian", "Guardian name and phone are required for minors.")
            );
        }

        if (!request.GuardianConsentSigned)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("Consent", "Guardian consent is required for child enrollment.")
            );
        }

        var guardError = await AthleteRegistrationHelpers.EnsureQuotaAndBranchAsync(
            tenantId,
            request.PrimaryBranchId,
            _currentUser,
            _athleteRepository,
            _featureChecker,
            _scopeResolver,
            ct
        );
        if (guardError is not null)
        {
            return Result.Failure<AthleteDto>(guardError);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!AgePolicy.IsMinor(request.DateOfBirth, today, 18))
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "DateOfBirth",
                    "Child athlete must be under 18 years of age. For athletes 18 and older, register as an adult athlete."
                )
            );
        }

        var guardianPhoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.GuardianPhone
        );
        if (!guardianPhoneCheck.IsValid || string.IsNullOrWhiteSpace(guardianPhoneCheck.Normalized))
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "GuardianPhone",
                    guardianPhoneCheck.ErrorMessage ?? "Invalid guardian phone number."
                )
            );
        }

        var emergencyPhoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.EmergencyContactPhone
        );
        if (!emergencyPhoneCheck.IsValid)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "EmergencyContactPhone",
                    emergencyPhoneCheck.ErrorMessage ?? "Invalid emergency contact phone number."
                )
            );
        }

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (
            string.Equals(tenantInfo?.CountryCode, "EG", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(request.NationalId)
        )
        {
            var nationalIdCheck = EgyptPhoneAndNationalIdValidator.ValidateEgyptianNationalId(
                request.NationalId
            );
            if (!nationalIdCheck.IsValid)
            {
                return Result.Failure<AthleteDto>(
                    Error.Validation(
                        "NationalId",
                        nationalIdCheck.ErrorMessage ?? "Invalid Egyptian National ID."
                    )
                );
            }
        }

        var fullNameEn = $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}";
        var dupError = await AthleteRegistrationHelpers.CheckDuplicateCandidateAsync(
            tenantId,
            fullNameEn,
            request.DateOfBirth,
            null,
            tenantInfo?.CountryCode,
            _athleteRepository,
            ct
        );
        if (dupError is not null)
        {
            return Result.Failure<AthleteDto>(dupError);
        }

        var childContactResult = await _contactContract.GetOrCreatePersonContactAsync(
            tenantId,
            fullNameEn,
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: true,
            phone: null,
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!childContactResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(childContactResult.Error);
        }

        var childContactId = childContactResult.Value;

        var guardianContactResult = await _contactContract.GetOrCreatePersonContactAsync(
            tenantId,
            request.GuardianName.Trim(),
            givenName: null,
            familyName: null,
            dateOfBirth: null,
            isMinor: false,
            phone: guardianPhoneCheck.Normalized,
            idempotencyKey: $"guardian_{guardianPhoneCheck.Normalized}",
            ct: ct
        );

        if (!guardianContactResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(guardianContactResult.Error);
        }

        var guardianContactId = guardianContactResult.Value;
        await _contactContract.EnsureGuardianRelationshipAsync(
            tenantId,
            guardianContactId,
            childContactId,
            ct
        );

        var profileResult = await _sportsContract.GetOrCreateAthleteProfileAsync(
            tenantId,
            childContactId,
            ct
        );
        if (!profileResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(profileResult.Error);
        }

        var profile = profileResult.Value;
        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var partResult = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                today,
                ct
            );
            if (!partResult.IsSuccess)
            {
                return Result.Failure<AthleteDto>(partResult.Error);
            }

            participations.Add(partResult.Value);
        }

        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = AthleteRegistrationHelpers.MintSecureQrToken();

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = childContactId,
            AthleteProfileId = profile.Id,
            GuardianContactId = guardianContactId,
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = null,
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AgePolicy.IsMinor(request.DateOfBirth, today, 18),
            NationalId = request.NationalId?.Trim(),
            GuardianName = request.GuardianName.Trim(),
            GuardianPhone = guardianPhoneCheck.Normalized,
            GuardianRelationship = request.GuardianRelationship.Trim(),
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = emergencyPhoneCheck.Normalized,
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = request.GuardianConsentSigned,
            IntakeDate = today,
            Status = "Active",
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = await AthleteRegistrationHelpers.ProjectAthleteDtoAsync(
            athlete,
            participations,
            _currentUser,
            tenantId,
            _safeguardingEvaluator,
            ct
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
) : ICommand<AthleteDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-athletes";
}

public sealed class RegisterAdultAthleteCommandHandler
    : IRequestHandler<RegisterAdultAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IContactsContract _contactContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;

    public RegisterAdultAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        IContactsContract contactContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver scopeResolver,
        ITenantInfoResolver tenantInfoResolver
    )
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _contactContract = contactContract;
        _numberGenerator = numberGenerator;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<AthleteDto>> Handle(
        RegisterAdultAthleteCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (
            string.IsNullOrWhiteSpace(request.FirstNameEn)
            || string.IsNullOrWhiteSpace(request.LastNameEn)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameEn", "English full name is required.")
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.FirstNameAr)
            || string.IsNullOrWhiteSpace(request.LastNameAr)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameAr", "Arabic full name is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(request.PhoneNumber) || request.PhoneNumber.Trim().Length < 7)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "PhoneNumber",
                    "Contact phone number is required and must be valid for adult athletes."
                )
            );
        }

        var guardError = await AthleteRegistrationHelpers.EnsureQuotaAndBranchAsync(
            tenantId,
            request.PrimaryBranchId,
            _currentUser,
            _athleteRepository,
            _featureChecker,
            _scopeResolver,
            ct
        );
        if (guardError is not null)
        {
            return Result.Failure<AthleteDto>(guardError);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (AgePolicy.ExactAge(request.DateOfBirth, today) < 18)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "DateOfBirth",
                    "Adult athlete must be at least 18 years of age. For athletes under 18, use child registration with a legal guardian."
                )
            );
        }

        var phoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.PhoneNumber
        );
        if (!phoneCheck.IsValid || string.IsNullOrWhiteSpace(phoneCheck.Normalized))
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "PhoneNumber",
                    phoneCheck.ErrorMessage
                        ?? "Contact phone number is required and must be valid for adult athletes."
                )
            );
        }

        var emergencyPhoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.EmergencyContactPhone
        );
        if (!emergencyPhoneCheck.IsValid)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "EmergencyContactPhone",
                    emergencyPhoneCheck.ErrorMessage ?? "Invalid emergency contact phone number."
                )
            );
        }

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (
            string.Equals(tenantInfo?.CountryCode, "EG", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(request.NationalId)
        )
        {
            var nationalIdCheck = EgyptPhoneAndNationalIdValidator.ValidateEgyptianNationalId(
                request.NationalId
            );
            if (!nationalIdCheck.IsValid)
            {
                return Result.Failure<AthleteDto>(
                    Error.Validation(
                        "NationalId",
                        nationalIdCheck.ErrorMessage ?? "Invalid Egyptian National ID."
                    )
                );
            }
        }

        var fullNameEn = $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}";
        var dupError = await AthleteRegistrationHelpers.CheckDuplicateCandidateAsync(
            tenantId,
            fullNameEn,
            request.DateOfBirth,
            phoneCheck.Normalized,
            tenantInfo?.CountryCode,
            _athleteRepository,
            ct
        );
        if (dupError is not null)
        {
            return Result.Failure<AthleteDto>(dupError);
        }

        var contactResult = await _contactContract.GetOrCreatePersonContactAsync(
            tenantId,
            fullNameEn,
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: false,
            phone: phoneCheck.Normalized,
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!contactResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(contactResult.Error);
        }

        var contactId = contactResult.Value;
        var profileResult = await _sportsContract.GetOrCreateAthleteProfileAsync(
            tenantId,
            contactId,
            ct
        );
        if (!profileResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(profileResult.Error);
        }

        var profile = profileResult.Value;
        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var partResult = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                today,
                ct
            );
            if (!partResult.IsSuccess)
            {
                return Result.Failure<AthleteDto>(partResult.Error);
            }

            participations.Add(partResult.Value);
        }

        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = AthleteRegistrationHelpers.MintSecureQrToken();

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            AthleteProfileId = profile.Id,
            GuardianContactId = null,
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = phoneCheck.Normalized,
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AgePolicy.IsMinor(request.DateOfBirth, today, 18),
            NationalId = request.NationalId?.Trim(),
            GuardianName = null,
            GuardianPhone = null,
            GuardianRelationship = null,
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = emergencyPhoneCheck.Normalized,
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = false,
            IntakeDate = today,
            Status = "Active",
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new AthleteDto(
            athlete.Id,
            athlete.ContactId,
            athlete.AthleteProfileId,
            athlete.GuardianContactId,
            athlete.PrimaryBranchId,
            athlete.MembershipNumber,
            athlete.PhoneNumber,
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
) : ICommand<AthleteSportParticipationDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class AddAthleteSportParticipationCommandHandler
    : IRequestHandler<AddAthleteSportParticipationCommand, Result<AthleteSportParticipationDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public AddAthleteSportParticipationCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<AthleteSportParticipationDto>> Handle(
        AddAthleteSportParticipationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteSportParticipationDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<AthleteSportParticipationDto>(
                Error.NotFound("Athlete not found.")
            );
        }

        if (!_currentUser.IsSystemProtectedUser)
        {
            if (athlete.PrimaryBranchId.HasValue)
            {
                if (
                    !await _scopeResolver.CanAccessBranchAsync(
                        tenantId,
                        athlete.PrimaryBranchId.Value,
                        "branches.scope-override",
                        ct
                    )
                )
                {
                    return Result.Failure<AthleteSportParticipationDto>(
                        Error.NotFound("Athlete not found.")
                    );
                }
            }
            else if (!_currentUser.HasPermission("branches.scope-override"))
            {
                return Result.Failure<AthleteSportParticipationDto>(
                    Error.NotFound("Athlete not found.")
                );
            }
        }

        var existingResult = await _sportsContract.GetAthleteParticipationsAsync(
            athlete.AthleteProfileId,
            athlete.TenantId,
            ct
        );
        if (!existingResult.IsSuccess)
        {
            return Result.Failure<AthleteSportParticipationDto>(existingResult.Error);
        }

        if (existingResult.Value.Any(p => p.SportId == request.SportId && p.IsActive))
        {
            return Result.Failure<AthleteSportParticipationDto>(
                Error.Conflict("Athlete is already actively participating in this sport.")
            );
        }

        return await _sportsContract.AddSportParticipationAsync(
            tenantId,
            athlete.AthleteProfileId,
            request.SportId,
            request.DisciplineId,
            request.SkillLevel,
            DateOnly.FromDateTime(DateTime.UtcNow),
            ct
        );
    }
}

public sealed record LinkSiblingAthleteCommand(
    Guid GuardianContactId,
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
) : ICommand<AthleteDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-athletes";
}

public sealed class LinkSiblingAthleteCommandHandler
    : IRequestHandler<LinkSiblingAthleteCommand, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IContactsContract _contactContract;
    private readonly IAthleteNumberGenerator _numberGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IContextualFieldRestrictionEvaluator _safeguardingEvaluator;

    public LinkSiblingAthleteCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        IContactsContract contactContract,
        IAthleteNumberGenerator numberGenerator,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver scopeResolver,
        ITenantInfoResolver tenantInfoResolver,
        IContextualFieldRestrictionEvaluator safeguardingEvaluator
    )
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _contactContract = contactContract;
        _numberGenerator = numberGenerator;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _safeguardingEvaluator = safeguardingEvaluator;
    }

    public async Task<Result<AthleteDto>> Handle(
        LinkSiblingAthleteCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (
            string.IsNullOrWhiteSpace(request.FirstNameEn)
            || string.IsNullOrWhiteSpace(request.LastNameEn)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameEn", "English full name is required.")
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.FirstNameAr)
            || string.IsNullOrWhiteSpace(request.LastNameAr)
        )
        {
            return Result.Failure<AthleteDto>(
                Error.Validation("NameAr", "Arabic full name is required.")
            );
        }

        if (!request.GuardianConsentSigned)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "Consent",
                    "Guardian consent is required for sibling registration."
                )
            );
        }

        var guardError = await AthleteRegistrationHelpers.EnsureQuotaAndBranchAsync(
            tenantId,
            request.PrimaryBranchId,
            _currentUser,
            _athleteRepository,
            _featureChecker,
            _scopeResolver,
            ct
        );
        if (guardError is not null)
        {
            return Result.Failure<AthleteDto>(guardError);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!AgePolicy.IsMinor(request.DateOfBirth, today, 18))
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "DateOfBirth",
                    "Child athlete must be under 18 years of age. For athletes 18 and older, register as an adult athlete."
                )
            );
        }

        var guardianPerson = await _contactContract.GetPersonByContactIdAsync(
            tenantId,
            request.GuardianContactId,
            ct
        );
        if (!guardianPerson.IsSuccess)
        {
            return Result.Failure<AthleteDto>(
                Error.NotFound("Guardian contact was not found in Contacts.")
            );
        }

        var guardianPhoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.GuardianPhone
        );
        if (!guardianPhoneCheck.IsValid || string.IsNullOrWhiteSpace(guardianPhoneCheck.Normalized))
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "GuardianPhone",
                    guardianPhoneCheck.ErrorMessage ?? "Invalid guardian phone number."
                )
            );
        }

        var emergencyPhoneCheck = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(
            request.EmergencyContactPhone
        );
        if (!emergencyPhoneCheck.IsValid)
        {
            return Result.Failure<AthleteDto>(
                Error.Validation(
                    "EmergencyContactPhone",
                    emergencyPhoneCheck.ErrorMessage ?? "Invalid emergency contact phone number."
                )
            );
        }

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (
            string.Equals(tenantInfo?.CountryCode, "EG", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(request.NationalId)
        )
        {
            var nationalIdCheck = EgyptPhoneAndNationalIdValidator.ValidateEgyptianNationalId(
                request.NationalId
            );
            if (!nationalIdCheck.IsValid)
            {
                return Result.Failure<AthleteDto>(
                    Error.Validation(
                        "NationalId",
                        nationalIdCheck.ErrorMessage ?? "Invalid Egyptian National ID."
                    )
                );
            }
        }

        var fullNameEn = $"{request.FirstNameEn.Trim()} {request.LastNameEn.Trim()}";
        var dupError = await AthleteRegistrationHelpers.CheckDuplicateCandidateAsync(
            tenantId,
            fullNameEn,
            request.DateOfBirth,
            null,
            tenantInfo?.CountryCode,
            _athleteRepository,
            ct
        );
        if (dupError is not null)
        {
            return Result.Failure<AthleteDto>(dupError);
        }

        var childContactResult = await _contactContract.GetOrCreatePersonContactAsync(
            tenantId,
            fullNameEn,
            request.FirstNameEn.Trim(),
            request.LastNameEn.Trim(),
            request.DateOfBirth,
            isMinor: true,
            phone: null,
            idempotencyKey: request.NationalId,
            ct: ct
        );

        if (!childContactResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(childContactResult.Error);
        }

        var childContactId = childContactResult.Value;
        await _contactContract.EnsureGuardianRelationshipAsync(
            tenantId,
            request.GuardianContactId,
            childContactId,
            ct
        );

        var profileResult = await _sportsContract.GetOrCreateAthleteProfileAsync(
            tenantId,
            childContactId,
            ct
        );
        if (!profileResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(profileResult.Error);
        }

        var profile = profileResult.Value;
        var participations = new List<AthleteSportParticipationDto>();
        if (request.InitialSportId.HasValue)
        {
            var partResult = await _sportsContract.AddSportParticipationAsync(
                tenantId,
                profile.Id,
                request.InitialSportId.Value,
                request.InitialDisciplineId,
                request.InitialSkillLevel,
                today,
                ct
            );
            if (!partResult.IsSuccess)
            {
                return Result.Failure<AthleteDto>(partResult.Error);
            }

            participations.Add(partResult.Value);
        }

        var membershipNumber = await _numberGenerator.NextAthleteNumberAsync(tenantId, ct);
        var qrCodeToken = AthleteRegistrationHelpers.MintSecureQrToken();

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = childContactId,
            AthleteProfileId = profile.Id,
            GuardianContactId = request.GuardianContactId,
            PrimaryBranchId = request.PrimaryBranchId,
            MembershipNumber = membershipNumber,
            PhoneNumber = null,
            QrCodeToken = qrCodeToken,
            FirstNameEn = request.FirstNameEn.Trim(),
            LastNameEn = request.LastNameEn.Trim(),
            FirstNameAr = request.FirstNameAr.Trim(),
            LastNameAr = request.LastNameAr.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            IsMinor = AgePolicy.IsMinor(request.DateOfBirth, today, 18),
            NationalId = request.NationalId?.Trim(),
            GuardianName = request.GuardianName.Trim(),
            GuardianPhone = guardianPhoneCheck.Normalized,
            GuardianRelationship = request.GuardianRelationship.Trim(),
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = emergencyPhoneCheck.Normalized,
            MedicalClearanceSigned = request.MedicalClearanceSigned,
            MedicalNotes = request.MedicalNotes?.Trim(),
            GuardianConsentSigned = request.GuardianConsentSigned,
            IntakeDate = today,
            Status = "Active",
        };

        await _athleteRepository.AddAsync(athlete, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = await AthleteRegistrationHelpers.ProjectAthleteDtoAsync(
            athlete,
            participations,
            _currentUser,
            tenantId,
            _safeguardingEvaluator,
            ct
        );
        return Result<AthleteDto>.Success(dto);
    }
}

public sealed record RotateAthleteQrCommand(Guid AthleteId)
    : ICommand<AthleteQrDto>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RotateAthleteQrCommandHandler
    : IRequestHandler<RotateAthleteQrCommand, Result<AthleteQrDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly IQrCodeGenerator _qrGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryption;

    public RotateAthleteQrCommandHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyUnitOfWork unitOfWork,
        IQrCodeGenerator qrGenerator,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAuditService auditService,
        IIdEncryptionService idEncryption
    )
    {
        _athleteRepository = athleteRepository;
        _unitOfWork = unitOfWork;
        _qrGenerator = qrGenerator;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver ?? throw new ArgumentNullException(nameof(scopeResolver));
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        _idEncryption = idEncryption ?? throw new ArgumentNullException(nameof(idEncryption));
    }

    public async Task<Result<AthleteQrDto>> Handle(
        RotateAthleteQrCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AthleteQrDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);

        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<AthleteQrDto>(Error.NotFound("Athlete not found."));
        }

        if (!_currentUser.IsSystemProtectedUser)
        {
            if (athlete.PrimaryBranchId.HasValue)
            {
                if (
                    !await _scopeResolver.CanAccessBranchAsync(
                        tenantId,
                        athlete.PrimaryBranchId.Value,
                        "branches.scope-override",
                        ct
                    )
                )
                {
                    return Result.Failure<AthleteQrDto>(Error.NotFound("Athlete not found."));
                }
            }
            else if (!_currentUser.HasPermission("branches.scope-override"))
            {
                return Result.Failure<AthleteQrDto>(Error.NotFound("Athlete not found."));
            }
        }

        var newToken = AthleteRegistrationHelpers.MintSecureQrToken();
        athlete.QrCodeToken = newToken;
        _athleteRepository.Update(athlete);
        await _unitOfWork.SaveChangesAsync(ct);

        var encryptedAthleteId = _idEncryption.Encrypt(athlete.Id);
        await _auditService.LogSecurityEventAsync(
            "ACADEMY_ATHLETE_QR_ROTATED",
            $"TenantId={tenantId};AthleteId={encryptedAthleteId};ActorId={_currentUser.Id}",
            ct
        );

        var cardUrl = $"/academy/card/{Uri.EscapeDataString(newToken)}";
        var qrCodeDataUri = _qrGenerator.GeneratePngDataUri(cardUrl);

        return Result<AthleteQrDto>.Success(
            new AthleteQrDto(athlete.MembershipNumber, newToken, cardUrl, qrCodeDataUri)
        );
    }
}
