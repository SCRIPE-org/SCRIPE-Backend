using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace Academy.Application.Queries;

// ==========================================
// 1. Get Training Groups (List/Filtered)
// ==========================================
public sealed record GetTrainingGroupsQuery(
    Guid? OfferingId = null,
    Guid? BranchId = null,
    TrainingGroupStatus? Status = null
) : IQuery<Result<IReadOnlyList<TrainingGroupDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetTrainingGroupsQueryHandler
    : IRequestHandler<GetTrainingGroupsQuery, Result<IReadOnlyList<TrainingGroupDto>>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IPersonnelDirectoryReader _personnelDirectory;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetTrainingGroupsQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IPersonnelDirectoryReader personnelDirectory,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _coachRepository = coachRepository;
        _personnelDirectory = personnelDirectory;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<IReadOnlyList<TrainingGroupDto>>> Handle(
        GetTrainingGroupsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
            return Result.Failure<IReadOnlyList<TrainingGroupDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
            return Result.Failure<IReadOnlyList<TrainingGroupDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );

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
                return Result.Failure<IReadOnlyList<TrainingGroupDto>>(
                    Error.Forbidden("You do not have authorization to view groups for this branch.")
                );
        }

        var allOfferings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted,
            ct
        );
        var offeringDict = allOfferings.ToDictionary(o => o.Id);

        HashSet<Guid>? accessibleBranches = null;
        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
        {
            var distinctBranches = allOfferings.Select(o => o.BranchId).Distinct().ToList();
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
            "academy-groups.view"
        ) ?? false;
        HashSet<Guid>? assignedGroupSet = null;
        if (isAssignmentRestricted && _assignmentScopeGuard != null)
        {
            assignedGroupSet = (
                await _assignmentScopeGuard.GetAssignedGroupIdsAsync(tenantId, ct)
            ).ToHashSet();
            if (assignedGroupSet.Count == 0)
            {
                return Result<IReadOnlyList<TrainingGroupDto>>.Success(
                    (IReadOnlyList<TrainingGroupDto>)Array.Empty<TrainingGroupDto>()
                );
            }
        }

        var allGroups = await _groupRepository.FindAsync(
            g => g.TenantId == tenantId && !g.IsDeleted,
            ct
        );
        var query = allGroups.AsEnumerable();

        if (request.OfferingId.HasValue)
        {
            query = query.Where(g => g.OfferingId == request.OfferingId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(g => g.Status == request.Status.Value);
        }

        if (assignedGroupSet != null)
        {
            query = query.Where(g => assignedGroupSet.Contains(g.Id));
        }

        var allCoaches = await _coachRepository.FindAsync(
            c => c.TenantId == tenantId && !c.IsDeleted && c.IsActive && c.UnassignedDate == null,
            ct
        );

        var resultList = new List<TrainingGroupDto>();

        foreach (var group in query.OrderBy(g => g.NameEn))
        {
            if (!offeringDict.TryGetValue(group.OfferingId, out var offering))
                continue;

            if (request.BranchId.HasValue && offering.BranchId != request.BranchId.Value)
                continue;

            if (accessibleBranches != null && !accessibleBranches.Contains(offering.BranchId))
                continue;

            var groupCoaches = allCoaches.Where(c => c.GroupId == group.Id).ToList();
            var coachDtos = new List<GroupCoachDto>();

            foreach (var coach in groupCoaches)
            {
                var staffRes = await _personnelDirectory.GetByIdAsync(
                    tenantId,
                    coach.StaffMemberId,
                    ct
                );
                coachDtos.Add(
                    new GroupCoachDto(
                        coach.Id,
                        coach.GroupId,
                        coach.StaffMemberId,
                        staffRes.IsSuccess ? staffRes.Value.FullName : "Unknown Coach",
                        staffRes.IsSuccess ? staffRes.Value.Email : null,
                        coach.Role.ToString(),
                        coach.AssignedDate,
                        coach.UnassignedDate,
                        coach.IsActive
                    )
                );
            }

            IReadOnlyList<int>? scheduleDays = null;
            if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
            {
                scheduleDays = group
                    .ScheduleDaysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(int.Parse)
                    .ToList();
            }

            var program =
                _programRepository != null
                    ? await _programRepository.GetByIdAsync(offering.ProgramId, ct)
                    : null;
            var season =
                _seasonRepository != null
                    ? await _seasonRepository.GetByIdAsync(offering.SeasonId, ct)
                    : null;

            resultList.Add(
                new TrainingGroupDto(
                    group.Id,
                    group.OfferingId,
                    offering.NameEn,
                    offering.NameAr,
                    offering.BranchId,
                    group.NameEn,
                    group.NameAr,
                    group.Code,
                    group.MinCapacity,
                    group.MaxCapacity,
                    group.ActiveMemberCount,
                    group.Status.ToString(),
                    group.ScheduleDescriptionEn,
                    group.ScheduleDescriptionAr,
                    coachDtos,
                    scheduleDays,
                    group.ScheduleStartTime,
                    group.ScheduleEndTime,
                    group.ScheduleTimeZoneId,
                    program?.MinAge,
                    program?.MaxAge,
                    season != null
                        ? AcademyAgePolicy.SeasonReferenceYear(season.StartDate, season.EndDate)
                        : null,
                    GroupCapacityPolicy
                        .GetCapacityStatus(group.ActiveMemberCount, group.MaxCapacity)
                        .ToString()
                )
            );
        }

        return resultList;
    }
}

// ==========================================
// 2. Get Training Group By Id
// ==========================================
public sealed record GetTrainingGroupByIdQuery(Guid Id)
    : IQuery<Result<TrainingGroupDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetTrainingGroupByIdQueryHandler
    : IRequestHandler<GetTrainingGroupByIdQuery, Result<TrainingGroupDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IPersonnelDirectoryReader _personnelDirectory;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetTrainingGroupByIdQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IPersonnelDirectoryReader personnelDirectory,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _coachRepository = coachRepository;
        _personnelDirectory = personnelDirectory;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<TrainingGroupDto>> Handle(
        GetTrainingGroupByIdQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
            return Result.Failure<TrainingGroupDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
            return Result.Failure<TrainingGroupDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );

        var group = await _groupRepository.GetByIdAsync(request.Id, ct);
        if (group == null || group.TenantId != tenantId || group.IsDeleted)
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !await _scopeResolver!.CanAccessBranchAsync(
                tenantId,
                offering.BranchId,
                "branches.scope-override",
                ct
            )
        )
        {
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));
        }

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted("academy-groups.view") == true
            && !await _assignmentScopeGuard.IsAssignedCoachForGroupAsync(tenantId, group.Id, ct)
        )
        {
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));
        }

        var groupCoaches = await _coachRepository.FindAsync(
            c =>
                c.TenantId == tenantId
                && !c.IsDeleted
                && c.GroupId == group.Id
                && c.IsActive
                && c.UnassignedDate == null,
            ct
        );

        var coachDtos = new List<GroupCoachDto>();
        foreach (var coach in groupCoaches)
        {
            var staffRes = await _personnelDirectory.GetByIdAsync(
                tenantId,
                coach.StaffMemberId,
                ct
            );
            coachDtos.Add(
                new GroupCoachDto(
                    coach.Id,
                    coach.GroupId,
                    coach.StaffMemberId,
                    staffRes.IsSuccess ? staffRes.Value.FullName : "Unknown Coach",
                    staffRes.IsSuccess ? staffRes.Value.Email : null,
                    coach.Role.ToString(),
                    coach.AssignedDate,
                    coach.UnassignedDate,
                    coach.IsActive
                )
            );
        }

        IReadOnlyList<int>? scheduleDays = null;
        if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
        {
            scheduleDays = group
                .ScheduleDaysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToList();
        }

        var program =
            _programRepository != null
                ? await _programRepository.GetByIdAsync(offering.ProgramId, ct)
                : null;
        var season =
            _seasonRepository != null
                ? await _seasonRepository.GetByIdAsync(offering.SeasonId, ct)
                : null;

        return new TrainingGroupDto(
            group.Id,
            group.OfferingId,
            offering.NameEn,
            offering.NameAr,
            offering.BranchId,
            group.NameEn,
            group.NameAr,
            group.Code,
            group.MinCapacity,
            group.MaxCapacity,
            group.ActiveMemberCount,
            group.Status.ToString(),
            group.ScheduleDescriptionEn,
            group.ScheduleDescriptionAr,
            coachDtos,
            scheduleDays,
            group.ScheduleStartTime,
            group.ScheduleEndTime,
            group.ScheduleTimeZoneId,
            program?.MinAge,
            program?.MaxAge,
            season != null
                ? AcademyAgePolicy.SeasonReferenceYear(season.StartDate, season.EndDate)
                : null,
            GroupCapacityPolicy
                .GetCapacityStatus(group.ActiveMemberCount, group.MaxCapacity)
                .ToString()
        );
    }
}

// ==========================================
// 3. Get Group Roster (Active / Historical Members)
// ==========================================
public sealed record GetGroupRosterQuery(Guid GroupId, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<GroupRosterItemDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetGroupRosterQueryHandler
    : IRequestHandler<GetGroupRosterQuery, Result<IReadOnlyList<GroupRosterItemDto>>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetGroupRosterQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<GroupRosterItemDto>>> Handle(
        GetGroupRosterQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId || group.IsDeleted)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.NotFound("Training group not found.")
            );

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.NotFound("Training group not found.")
            );

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !await _scopeResolver!.CanAccessBranchAsync(
                tenantId,
                offering.BranchId,
                "branches.scope-override",
                ct
            )
        )
        {
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.NotFound("Training group not found.")
            );
        }

        var isAssignedCoach =
            _assignmentScopeGuard != null
            && await _assignmentScopeGuard.IsAssignedCoachForGroupAsync(tenantId, group.Id, ct);

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted("academy-groups.view") == true
            && !isAssignedCoach
        )
        {
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(
                Error.NotFound("Training group not found.")
            );
        }

        var flsRestrictedFields =
            _restrictedFieldsResolver != null
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("academy-athletes", ct)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var isDobRestricted =
            flsRestrictedFields.Contains("DateOfBirth")
            || (
                !(
                    _currentUser.IsSystemProtectedAdmin
                    || _currentUser.HasPermission("academy-safeguarding.view")
                    || _currentUser.HasPermission("academy-athletes.view")
                    || _currentUser.HasPermission("academy-enrollments.view")
                    || _currentUser.HasPermission("compliance_dsr.view")
                    || isAssignedCoach
                )
            );

        var allMemberships = await _membershipRepository.FindAsync(
            m => m.TenantId == tenantId && !m.IsDeleted && m.GroupId == group.Id,
            ct
        );
        var groupMemberships = request.ActiveOnly
            ? allMemberships.Where(m => m.Status == GroupMembershipStatus.Active)
            : allMemberships;

        var roster = new List<GroupRosterItemDto>();

        foreach (var membership in groupMemberships.OrderBy(m => m.StartDate))
        {
            var athlete = await _athleteRepository.GetByIdAsync(membership.AthleteId, ct);
            var enrollment = await _enrollmentRepository.GetByIdAsync(membership.EnrollmentId, ct);

            string? guardianName = null;
            string? emergencyContactName = null;
            string? emergencyContactPhone = null;
            DateOnly? dob = null;

            if (athlete != null)
            {
                var sanitized = YouthSafeguardingPolicy.SanitizeForUser(
                    new YouthAthleteRecord(
                        athlete.Id,
                        $"{athlete.FirstNameEn} {athlete.LastNameEn}",
                        athlete.DateOfBirth,
                        null,
                        membership.Status.ToString(),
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

                guardianName = flsRestrictedFields.Contains("GuardianName")
                    ? null
                    : sanitized.GuardianName;
                emergencyContactName = flsRestrictedFields.Contains("EmergencyContactName")
                    ? null
                    : sanitized.EmergencyContactName;
                emergencyContactPhone = flsRestrictedFields.Contains("EmergencyContactPhone")
                    ? null
                    : sanitized.EmergencyContactPhone;
                dob = isDobRestricted ? null : athlete.DateOfBirth;
            }

            roster.Add(
                new GroupRosterItemDto(
                    membership.Id,
                    membership.AthleteId,
                    athlete != null
                        ? $"{athlete.FirstNameEn} {athlete.LastNameEn}"
                        : "Unknown Athlete",
                    athlete != null
                        ? $"{athlete.FirstNameAr} {athlete.LastNameAr}"
                        : "رياضي غير معروف",
                    dob,
                    athlete?.Gender,
                    membership.EnrollmentId,
                    enrollment != null ? enrollment.Status.ToString() : "Unknown",
                    membership.StartDate,
                    membership.Status.ToString(),
                    guardianName,
                    emergencyContactPhone,
                    emergencyContactName,
                    emergencyContactPhone
                )
            );
        }

        return roster;
    }
}

// ==========================================
// 4. Get Available Qualified Coaches
// ==========================================
public sealed record GetAvailableCoachesQuery(Guid? SportId = null, Guid? BranchId = null)
    : IQuery<Result<IReadOnlyList<AvailableCoachDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAvailableCoachesQueryHandler
    : IRequestHandler<GetAvailableCoachesQuery, Result<IReadOnlyList<AvailableCoachDto>>>
{
    private readonly ISportsCoreContract _sportsCoreContract;
    private readonly IPersonnelDirectoryReader _personnelDirectory;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public GetAvailableCoachesQueryHandler(
        ISportsCoreContract sportsCoreContract,
        IPersonnelDirectoryReader personnelDirectory,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _sportsCoreContract = sportsCoreContract;
        _personnelDirectory = personnelDirectory;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<AvailableCoachDto>>> Handle(
        GetAvailableCoachesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
            return Result.Failure<IReadOnlyList<AvailableCoachDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );

        var tenantId = _currentUser.TenantId.Value;

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
                return Result.Failure<IReadOnlyList<AvailableCoachDto>>(
                    Error.Forbidden("Access to coaches in this branch is not authorized.")
                );
        }

        var coachProfilesResult = await _sportsCoreContract.GetActiveCoachesBySportAsync(
            tenantId,
            request.SportId,
            ct
        );
        if (!coachProfilesResult.IsSuccess)
        {
            return Result.Failure<IReadOnlyList<AvailableCoachDto>>(coachProfilesResult.Error);
        }

        var coachProfiles = coachProfilesResult.Value;

        var result = new List<AvailableCoachDto>();
        foreach (var profile in coachProfiles)
        {
            var staffRes = await _personnelDirectory.GetByIdAsync(
                tenantId,
                profile.StaffMemberId,
                ct
            );
            if (!staffRes.IsSuccess || !staffRes.Value.IsActive)
            {
                continue;
            }

            if (request.BranchId.HasValue && staffRes.Value.IdentityUserId.HasValue)
            {
                var assignedUnits =
                    await _personnelDirectory.GetAssignedOrganizationUnitIdsForUserAsync(
                        tenantId,
                        staffRes.Value.IdentityUserId.Value,
                        ct
                    );
                if (assignedUnits.Count > 0 && !assignedUnits.Contains(request.BranchId.Value))
                {
                    continue;
                }
            }

            result.Add(
                new AvailableCoachDto(
                    profile.StaffMemberId,
                    staffRes.Value.FullName,
                    staffRes.Value.Email,
                    profile.SportId,
                    profile.SportNameEn,
                    profile.QualificationLevel,
                    profile.LicenseExpiryDate,
                    profile.SportNameAr
                )
            );
        }

        return result;
    }
}
