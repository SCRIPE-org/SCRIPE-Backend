using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;

namespace Academy.Application.Queries;

public sealed record GetAthletesQuery(
    Guid? BranchId = null,
    Guid? SportId = null,
    string? Search = null,
    bool? MinorsOnly = null,
    int Page = 1,
    int PageSize = 25,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<AthleteDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAthletesQueryHandler
    : IRequestHandler<GetAthletesQuery, Result<IReadOnlyList<AthleteDto>>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;

    public GetAthletesQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IAcademyRepository<GroupMembership> membershipRepository
    )
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _membershipRepository = membershipRepository;
    }

    public async Task<Result<IReadOnlyList<AthleteDto>>> Handle(
        GetAthletesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<AthleteDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<AthleteDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedUser)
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
                return Result.Failure<IReadOnlyList<AthleteDto>>(
                    Error.Forbidden("Access to athletes in this branch is not authorized.")
                );
            }
        }

        var athletes = await _athleteRepository.FindAsync(
            a => a.TenantId == tenantId && !a.IsDeleted,
            ct
        );

        if (request.BranchId.HasValue)
        {
            athletes = athletes.Where(a => a.PrimaryBranchId == request.BranchId.Value).ToList();
        }
        else if (!_currentUser.IsSystemProtectedUser && _scopeResolver != null)
        {
            var distinctBranches = athletes
                .Where(a => a.PrimaryBranchId.HasValue)
                .Select(a => a.PrimaryBranchId!.Value)
                .Distinct()
                .ToList();

            var accessibleBranches =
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

            var isTenantWide = _currentUser.HasPermission("branches.scope-override");
            athletes = athletes
                .Where(a =>
                    a.PrimaryBranchId.HasValue
                        ? accessibleBranches.Contains(a.PrimaryBranchId.Value)
                        : isTenantWide
                )
                .ToList();
        }

        var isAssignmentRestricted = _assignmentScopeGuard?.IsAssignmentRestricted(
            "academy-athletes.view"
        ) ?? false;
        if (
            isAssignmentRestricted
            && _assignmentScopeGuard != null
            && _membershipRepository != null
        )
        {
            var assignedGroupIds = await _assignmentScopeGuard.GetAssignedGroupIdsAsync(
                tenantId,
                ct
            );
            if (assignedGroupIds.Count == 0)
            {
                return Result<IReadOnlyList<AthleteDto>>.Success(
                    (IReadOnlyList<AthleteDto>)Array.Empty<AthleteDto>()
                );
            }

            var assignedGroupSet = assignedGroupIds.ToHashSet();
            var assignedAthleteIds = (
                await _membershipRepository.FindAsync(
                    m =>
                        m.TenantId == tenantId
                        && assignedGroupSet.Contains(m.GroupId)
                        && m.Status == GroupMembershipStatus.Active
                        && m.EndDate == null,
                    ct
                )
            )
                .Select(m => m.AthleteId)
                .ToHashSet();

            athletes = athletes.Where(a => assignedAthleteIds.Contains(a.Id)).ToList();
        }

        if (request.MinorsOnly.HasValue)
        {
            athletes = athletes
                .Where(a =>
                    (a.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(a.DateOfBirth))
                    == request.MinorsOnly.Value
                )
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLowerInvariant();
            var canSearchPhones = YouthSafeguardingPolicy.HasGuardianPhoneAuthority(
                new YouthSafeguardingContext(
                    _currentUser,
                    tenantId,
                    Guid.Empty,
                    isAssignmentRestricted,
                    false,
                    false
                )
            );

            athletes = athletes
                .Where(a =>
                    a.FirstNameEn.ToLowerInvariant().Contains(search)
                    || a.LastNameEn.ToLowerInvariant().Contains(search)
                    || a.FirstNameAr.ToLowerInvariant().Contains(search)
                    || a.LastNameAr.ToLowerInvariant().Contains(search)
                    || a.MembershipNumber.ToLowerInvariant().Contains(search)
                    || (
                        canSearchPhones
                        && a.GuardianPhone != null
                        && a.GuardianPhone.Contains(search)
                    )
                    || (canSearchPhones && a.PhoneNumber != null && a.PhoneNumber.Contains(search))
                )
                .ToList();
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var filtered = new List<AthleteDto>();

        foreach (var athlete in ApplySort(athletes, request.SortBy, request.SortDirection))
        {
            var partResult = await _sportsContract.GetAthleteParticipationsAsync(
                athlete.AthleteProfileId,
                athlete.TenantId,
                ct
            );
            if (!partResult.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<AthleteDto>>(partResult.Error);
            }

            var participations = partResult
                .Value.GroupBy(p => p.SportId)
                .Select(g => g.First())
                .ToList();

            if (
                request.SportId.HasValue
                && !participations.Any(p => p.SportId == request.SportId.Value)
            )
            {
                continue;
            }

            filtered.Add(
                ToSanitizedAthleteDto(athlete, participations, tenantId, isAssignmentRestricted)
            );
        }

        IReadOnlyList<AthleteDto> dtos = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Result<IReadOnlyList<AthleteDto>>.Success(dtos);
    }

    private static IEnumerable<AcademyAthlete> ApplySort(
        IReadOnlyList<AcademyAthlete> athletes,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "membershipnumber" => descending
                ? athletes
                    .OrderByDescending(a => a.MembershipNumber, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.MembershipNumber, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "firstname" or "firstnameen" or "name" or "fullname" => descending
                ? athletes
                    .OrderByDescending(a => a.FirstNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenByDescending(a => a.LastNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.FirstNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.LastNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "lastname" or "lastnameen" => descending
                ? athletes
                    .OrderByDescending(a => a.LastNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.LastNameEn, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "firstnamear" => descending
                ? athletes
                    .OrderByDescending(a => a.FirstNameAr, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.FirstNameAr, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "lastnamear" => descending
                ? athletes
                    .OrderByDescending(a => a.LastNameAr, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.LastNameAr, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "dateofbirth" or "dob" => descending
                ? athletes.OrderByDescending(a => a.DateOfBirth).ThenBy(a => a.Id)
                : athletes.OrderBy(a => a.DateOfBirth).ThenBy(a => a.Id),
            "gender" => descending
                ? athletes
                    .OrderByDescending(a => a.Gender, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.Gender, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "isminor" => descending
                ? athletes
                    .OrderByDescending(a =>
                        a.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(a.DateOfBirth)
                    )
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a =>
                        a.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(a.DateOfBirth)
                    )
                    .ThenBy(a => a.Id),
            "medicalclearancesigned" => descending
                ? athletes.OrderByDescending(a => a.MedicalClearanceSigned).ThenBy(a => a.Id)
                : athletes.OrderBy(a => a.MedicalClearanceSigned).ThenBy(a => a.Id),
            "guardianconsentsigned" => descending
                ? athletes.OrderByDescending(a => a.GuardianConsentSigned).ThenBy(a => a.Id)
                : athletes.OrderBy(a => a.GuardianConsentSigned).ThenBy(a => a.Id),
            "intakedate" => descending
                ? athletes.OrderByDescending(a => a.IntakeDate).ThenBy(a => a.Id)
                : athletes.OrderBy(a => a.IntakeDate).ThenBy(a => a.Id),
            "status" => descending
                ? athletes
                    .OrderByDescending(a => a.Status, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id)
                : athletes
                    .OrderBy(a => a.Status, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Id),
            "createdat" => descending
                ? athletes.OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
                : athletes.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id),
            _ => athletes
                .OrderBy(a => a.MembershipNumber, StringComparer.Ordinal)
                .ThenBy(a => a.Id),
        };
    }

    internal AthleteDto ToSanitizedAthleteDto(
        AcademyAthlete athlete,
        IReadOnlyList<AthleteSportParticipationDto> participations,
        Guid tenantId,
        bool isAssignedCoach
    )
    {
        var isMinor =
            athlete.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(athlete.DateOfBirth);
        var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
            new YouthAthleteRecord(
                athlete.Id,
                $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                athlete.DateOfBirth,
                null,
                athlete.Status,
                athlete.NationalId,
                athlete.MedicalNotes,
                athlete.GuardianName,
                athlete.GuardianPhone,
                athlete.EmergencyContactName,
                athlete.EmergencyContactPhone
            ),
            _currentUser,
            tenantId,
            isAssignedCoachForSession: isAssignedCoach
        );

        return new AthleteDto(
            athlete.Id,
            athlete.ContactId,
            athlete.AthleteProfileId,
            athlete.GuardianContactId,
            athlete.PrimaryBranchId,
            athlete.MembershipNumber,
            isMinor ? null : athlete.PhoneNumber,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            athlete.DateOfBirth,
            athlete.Gender,
            isMinor,
            sanitized.NationalId,
            sanitized.GuardianName,
            sanitized.GuardianPhone,
            athlete.GuardianRelationship,
            sanitized.EmergencyContactName,
            sanitized.EmergencyContactPhone,
            athlete.MedicalClearanceSigned,
            sanitized.MedicalNotes,
            athlete.GuardianConsentSigned,
            athlete.IntakeDate,
            athlete.Status,
            participations
        );
    }
}

public sealed record GetAthleteByIdQuery(Guid AthleteId)
    : IQuery<Result<AthleteDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAthleteByIdQueryHandler
    : IRequestHandler<GetAthleteByIdQuery, Result<AthleteDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetAthleteByIdQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _athleteRepository = athleteRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<AthleteDto>> Handle(GetAthleteByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<AthleteDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
        {
            return Result.Failure<AthleteDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<AthleteDto>(Error.NotFound("Athlete not found."));
        }

        var isAssignedCoach =
            _assignmentScopeGuard != null
            && await _assignmentScopeGuard.IsAssignedCoachForAthleteAsync(tenantId, athlete.Id, ct);

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted("academy-athletes.view") == true
            && !isAssignedCoach
        )
        {
            return Result.Failure<AthleteDto>(Error.NotFound("Athlete not found."));
        }

        if (!_currentUser.IsSystemProtectedUser && !isAssignedCoach)
        {
            if (athlete.PrimaryBranchId.HasValue)
            {
                if (
                    !await _scopeResolver!.CanAccessBranchAsync(
                        tenantId,
                        athlete.PrimaryBranchId.Value,
                        "branches.scope-override",
                        ct
                    )
                )
                {
                    return Result.Failure<AthleteDto>(Error.NotFound("Athlete not found."));
                }
            }
            else if (!_currentUser.HasPermission("branches.scope-override"))
            {
                return Result.Failure<AthleteDto>(Error.NotFound("Athlete not found."));
            }
        }

        var partResult = await _sportsContract.GetAthleteParticipationsAsync(
            athlete.AthleteProfileId,
            athlete.TenantId,
            ct
        );
        if (!partResult.IsSuccess)
        {
            return Result.Failure<AthleteDto>(partResult.Error);
        }

        var participations = partResult
            .Value.GroupBy(p => p.SportId)
            .Select(g => g.First())
            .ToList();

        var isMinor =
            athlete.IsMinor || YouthSafeguardingPolicy.IsMinorByDateOfBirth(athlete.DateOfBirth);
        var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
            new YouthAthleteRecord(
                athlete.Id,
                $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                athlete.DateOfBirth,
                null,
                athlete.Status,
                athlete.NationalId,
                athlete.MedicalNotes,
                athlete.GuardianName,
                athlete.GuardianPhone,
                athlete.EmergencyContactName,
                athlete.EmergencyContactPhone
            ),
            _currentUser,
            tenantId,
            isAssignedCoachForSession: isAssignedCoach
        );

        var dto = new AthleteDto(
            athlete.Id,
            athlete.ContactId,
            athlete.AthleteProfileId,
            athlete.GuardianContactId,
            athlete.PrimaryBranchId,
            athlete.MembershipNumber,
            isMinor ? null : athlete.PhoneNumber,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            athlete.DateOfBirth,
            athlete.Gender,
            isMinor,
            sanitized.NationalId,
            sanitized.GuardianName,
            sanitized.GuardianPhone,
            athlete.GuardianRelationship,
            sanitized.EmergencyContactName,
            sanitized.EmergencyContactPhone,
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

public sealed record GetAthleteCardQuery(string CardToken) : IQuery<Result<AthleteCardDto>>;

public sealed class GetAthleteCardQueryHandler
    : IRequestHandler<GetAthleteCardQuery, Result<AthleteCardDto>>
{
    private const int MaxCardTokenLength = 128;

    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IFeatureChecker _featureChecker;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IBranchOperationsReader _branchReader;
    private readonly IQrCodeGenerator? _qrGenerator;
    private readonly IRlsElevationScope? _rlsElevation;

    public GetAthleteCardQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISportsCoreContract sportsCoreContract,
        IFeatureChecker featureChecker,
        ITenantInfoResolver tenantInfoResolver,
        IBranchOperationsReader branchReader,
        IQrCodeGenerator? qrGenerator = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _athleteRepository = athleteRepository;
        _sportsCoreContract = sportsCoreContract;
        _featureChecker = featureChecker;
        _tenantInfoResolver = tenantInfoResolver;
        _branchReader = branchReader;
        _qrGenerator = qrGenerator;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<AthleteCardDto>> Handle(
        GetAthleteCardQuery request,
        CancellationToken ct
    )
    {
        var token = request.CardToken?.Trim();
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaxCardTokenLength)
        {
            return Result.Failure<AthleteCardDto>(
                Error.NotFound("Digital athlete card not found.")
            );
        }

        using var _ = _rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            "GetAthleteCardQueryHandler.ResolvePublicCard"
        );

        var athlete = await _athleteRepository.FirstOrDefaultIgnoreFiltersAsync(
            a => !a.IsDeleted && a.Status == "Active" && a.QrCodeToken == token,
            ct
        );

        if (athlete == null || !athlete.TenantId.HasValue || athlete.TenantId.Value == Guid.Empty)
        {
            return Result.Failure<AthleteCardDto>(
                Error.NotFound("Digital athlete card not found.")
            );
        }

        var tenantId = athlete.TenantId.Value;

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (tenantInfo is not { IsActive: true, IsSuspended: false, IsDeleted: false })
        {
            return Result.Failure<AthleteCardDto>(
                Error.NotFound("Digital athlete card not found.")
            );
        }

        if (!await _featureChecker.IsEnabledAsync(tenantId, "Academy.Enabled", ct))
        {
            return Result.Failure<AthleteCardDto>(
                Error.NotFound("Digital athlete card not found.")
            );
        }

        string? primaryBranchNameEn = null;
        string? primaryBranchNameAr = null;
        if (athlete.PrimaryBranchId.HasValue)
        {
            var branchResult = await _branchReader.GetActiveByIdAsync(
                tenantId,
                athlete.PrimaryBranchId.Value,
                ct
            );
            if (branchResult.IsSuccess)
            {
                primaryBranchNameEn = branchResult.Value.BranchName;
                primaryBranchNameAr = branchResult.Value.BranchName;
            }
        }

        IReadOnlyList<AthleteCardSportDto> sports = Array.Empty<AthleteCardSportDto>();
        var publicSportsResult = await _sportsCoreContract.GetPublicAthleteSportsAsync(
            tenantId,
            athlete.AthleteProfileId,
            ct
        );
        if (publicSportsResult.IsSuccess && publicSportsResult.Value != null)
        {
            sports = publicSportsResult
                .Value.Select(s => new AthleteCardSportDto(
                    s.SportNameEn,
                    s.SportNameAr,
                    s.DisciplineNameEn,
                    s.DisciplineNameAr
                ))
                .Distinct()
                .ToList();
        }

        var academyName = !string.IsNullOrWhiteSpace(tenantInfo.CompanyName)
            ? tenantInfo.CompanyName
            : tenantInfo.Name;

        var qrCodeDataUri = _qrGenerator?.GeneratePngDataUri(
            $"/academy/card/{Uri.EscapeDataString(athlete.QrCodeToken!)}"
        );

        var cardDto = new AthleteCardDto(
            athlete.MembershipNumber,
            athlete.FirstNameEn,
            athlete.LastNameEn,
            athlete.FirstNameAr,
            athlete.LastNameAr,
            academyName,
            academyName,
            primaryBranchNameEn,
            primaryBranchNameAr,
            sports,
            athlete.Status,
            athlete.IntakeDate,
            athlete.QrCodeToken!,
            qrCodeDataUri
        );

        return Result<AthleteCardDto>.Success(cardDto);
    }
}

public sealed record GetAthleteQrQuery(Guid AthleteId)
    : IQuery<Result<AthleteQrDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAthleteQrQueryHandler
    : IRequestHandler<GetAthleteQrQuery, Result<AthleteQrDto>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IQrCodeGenerator _qrGenerator;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetAthleteQrQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IQrCodeGenerator qrGenerator,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _athleteRepository = athleteRepository;
        _qrGenerator = qrGenerator;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<AthleteQrDto>> Handle(GetAthleteQrQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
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

        var isAssignedCoach = await _assignmentScopeGuard.IsAssignedCoachForAthleteAsync(
            tenantId,
            athlete.Id,
            ct
        );

        if (
            _assignmentScopeGuard.IsAssignmentRestricted("academy-athletes.view")
            && !isAssignedCoach
        )
        {
            return Result.Failure<AthleteQrDto>(Error.NotFound("Athlete not found."));
        }

        if (!_currentUser.IsSystemProtectedUser && !isAssignedCoach)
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

        if (string.IsNullOrWhiteSpace(athlete.QrCodeToken))
        {
            return Result.Failure<AthleteQrDto>(
                Error.NotFound(
                    "Athlete QR pass token is not provisioned; rotate QR pass to issue a token."
                )
            );
        }

        var cardUrl = $"/academy/card/{Uri.EscapeDataString(athlete.QrCodeToken)}";
        var qrCodeDataUri = _qrGenerator.GeneratePngDataUri(cardUrl);

        return Result<AthleteQrDto>.Success(
            new AthleteQrDto(athlete.MembershipNumber, athlete.QrCodeToken, cardUrl, qrCodeDataUri)
        );
    }
}

public sealed record SearchGuardiansQuery(string? Query = null, Guid? BranchId = null)
    : IQuery<Result<IReadOnlyList<GuardianSummaryDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class SearchGuardiansQueryHandler
    : IRequestHandler<SearchGuardiansQuery, Result<IReadOnlyList<GuardianSummaryDto>>>
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;

    public SearchGuardiansQueryHandler(
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IAcademyRepository<GroupMembership> membershipRepository
    )
    {
        _athleteRepository = athleteRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _membershipRepository = membershipRepository;
    }

    public async Task<Result<IReadOnlyList<GuardianSummaryDto>>> Handle(
        SearchGuardiansQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<GuardianSummaryDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<GuardianSummaryDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedUser)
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
                return Result.Failure<IReadOnlyList<GuardianSummaryDto>>(
                    Error.Forbidden("Access to guardians in this branch is not authorized.")
                );
            }
        }

        var athletes = await _athleteRepository.FindAsync(
            a => a.TenantId == tenantId && !a.IsDeleted && a.GuardianContactId != null,
            ct
        );

        if (request.BranchId.HasValue)
        {
            athletes = athletes.Where(a => a.PrimaryBranchId == request.BranchId.Value).ToList();
        }
        else if (!_currentUser.IsSystemProtectedUser && _scopeResolver != null)
        {
            var distinctBranches = athletes
                .Where(a => a.PrimaryBranchId.HasValue)
                .Select(a => a.PrimaryBranchId!.Value)
                .Distinct()
                .ToList();

            var accessibleBranches =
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

            var isTenantWide = _currentUser.HasPermission("branches.scope-override");
            athletes = athletes
                .Where(a =>
                    a.PrimaryBranchId.HasValue
                        ? accessibleBranches.Contains(a.PrimaryBranchId.Value)
                        : isTenantWide
                )
                .ToList();
        }

        var isAssignmentRestricted = _assignmentScopeGuard?.IsAssignmentRestricted(
            "academy-athletes.view"
        ) ?? false;
        if (
            isAssignmentRestricted
            && _assignmentScopeGuard != null
            && _membershipRepository != null
        )
        {
            var assignedGroupSet = (
                await _assignmentScopeGuard.GetAssignedGroupIdsAsync(tenantId, ct)
            ).ToHashSet();
            if (assignedGroupSet.Count == 0)
            {
                return Result<IReadOnlyList<GuardianSummaryDto>>.Success(
                    (IReadOnlyList<GuardianSummaryDto>)Array.Empty<GuardianSummaryDto>()
                );
            }

            var assignedAthleteIds = (
                await _membershipRepository.FindAsync(
                    m =>
                        m.TenantId == tenantId
                        && assignedGroupSet.Contains(m.GroupId)
                        && m.Status == GroupMembershipStatus.Active
                        && m.EndDate == null,
                    ct
                )
            )
                .Select(m => m.AthleteId)
                .ToHashSet();

            athletes = athletes.Where(a => assignedAthleteIds.Contains(a.Id)).ToList();
        }

        var canViewPhone = YouthSafeguardingPolicy.HasGuardianPhoneAuthority(
            new YouthSafeguardingContext(
                _currentUser,
                tenantId,
                Guid.Empty,
                isAssignmentRestricted,
                false,
                false
            )
        );

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim().ToLowerInvariant();
            athletes = athletes
                .Where(a =>
                    (a.GuardianName != null && a.GuardianName.ToLowerInvariant().Contains(q))
                    || (canViewPhone && a.GuardianPhone != null && a.GuardianPhone.Contains(q))
                )
                .ToList();
        }

        var grouped = athletes
            .GroupBy(a => a.GuardianContactId!.Value)
            .Select(g =>
            {
                var first = g.First();
                return new GuardianSummaryDto(
                    g.Key,
                    first.GuardianName ?? "Unknown Guardian",
                    canViewPhone ? (first.GuardianPhone ?? string.Empty) : string.Empty,
                    first.GuardianRelationship ?? "Guardian",
                    g.Count()
                );
            })
            .ToList();

        IReadOnlyList<GuardianSummaryDto> dtos = grouped;
        return Result<IReadOnlyList<GuardianSummaryDto>>.Success(dtos);
    }
}
