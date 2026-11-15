using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;

namespace Academy.Application.Queries;

// ==========================================
// 1. Get Training Groups (List/Filtered)
// ==========================================
public sealed record GetTrainingGroupsQuery(
    Guid? OfferingId = null,
    Guid? BranchId = null,
    TrainingGroupStatus? Status = null
) : IRequest<Result<IReadOnlyList<TrainingGroupDto>>>;

public sealed class GetTrainingGroupsQueryHandler : IRequestHandler<GetTrainingGroupsQuery, Result<IReadOnlyList<TrainingGroupDto>>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IStaffReader _staffReader;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;
    private readonly IAcademyRepository<AcademySeason>? _seasonRepository;

    public GetTrainingGroupsQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IStaffReader staffReader,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram>? programRepository = null,
        IAcademyRepository<AcademySeason>? seasonRepository = null)
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _coachRepository = coachRepository;
        _staffReader = staffReader;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
    }

    public async Task<Result<IReadOnlyList<TrainingGroupDto>>> Handle(GetTrainingGroupsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<IReadOnlyList<TrainingGroupDto>>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        if (request.BranchId.HasValue && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
            return Result.Failure<IReadOnlyList<TrainingGroupDto>>(Error.Forbidden("You do not have authorization to view groups for this branch."));

        var allOfferings = await _offeringRepository.GetAllAsync(ct);
        var offeringDict = allOfferings.ToDictionary(o => o.Id);

        var allGroups = await _groupRepository.GetAllAsync(ct);
        var query = allGroups.Where(g => g.TenantId == tenantId);

        if (request.OfferingId.HasValue)
        {
            query = query.Where(g => g.OfferingId == request.OfferingId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(g => g.Status == request.Status.Value);
        }

        var allCoaches = await _coachRepository.GetAllAsync(ct);
        var activeCoaches = allCoaches.Where(c => c.TenantId == tenantId && c.IsActive && c.UnassignedDate == null).ToList();

        var resultList = new List<TrainingGroupDto>();

        foreach (var group in query.OrderBy(g => g.NameEn))
        {
            if (!offeringDict.TryGetValue(group.OfferingId, out var offering))
                continue;

            // Branch authorization filter
            if (request.BranchId.HasValue && offering.BranchId != request.BranchId.Value)
                continue;

            if (!MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
                continue;

            var groupCoaches = activeCoaches.Where(c => c.GroupId == group.Id).ToList();
            var coachDtos = new List<GroupCoachDto>();

            foreach (var coach in groupCoaches)
            {
                var staffRes = await _staffReader.GetByIdAsync(tenantId, coach.StaffMemberId, ct);
                coachDtos.Add(new GroupCoachDto(
                    coach.Id,
                    coach.GroupId,
                    coach.StaffMemberId,
                    staffRes.IsSuccess ? staffRes.Value.FullName : "Unknown Coach",
                    staffRes.IsSuccess ? staffRes.Value.Email : null,
                    coach.Role.ToString(),
                    coach.AssignedDate,
                    coach.UnassignedDate,
                    coach.IsActive
                ));
            }

            IReadOnlyList<int>? scheduleDays = null;
            if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
            {
                scheduleDays = group.ScheduleDaysOfWeek
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(int.Parse)
                    .ToList();
            }

            var program = _programRepository != null ? await _programRepository.GetByIdAsync(offering.ProgramId, ct) : null;
            var season = _seasonRepository != null ? await _seasonRepository.GetByIdAsync(offering.SeasonId, ct) : null;

            resultList.Add(new TrainingGroupDto(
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
                season != null ? AcademyAgePolicy.SeasonReferenceYear(season.StartDate, season.EndDate) : null,
                GroupCapacityPolicy.GetCapacityStatus(group.ActiveMemberCount, group.MaxCapacity).ToString()
            ));
        }

        return resultList;
    }
}

// ==========================================
// 2. Get Training Group By Id
// ==========================================
public sealed record GetTrainingGroupByIdQuery(Guid Id) : IRequest<Result<TrainingGroupDto>>;

public sealed class GetTrainingGroupByIdQueryHandler : IRequestHandler<GetTrainingGroupByIdQuery, Result<TrainingGroupDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IStaffReader _staffReader;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;
    private readonly IAcademyRepository<AcademySeason>? _seasonRepository;

    public GetTrainingGroupByIdQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IStaffReader staffReader,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram>? programRepository = null,
        IAcademyRepository<AcademySeason>? seasonRepository = null)
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _coachRepository = coachRepository;
        _staffReader = staffReader;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
    }

    public async Task<Result<TrainingGroupDto>> Handle(GetTrainingGroupByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<TrainingGroupDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.Id, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<TrainingGroupDto>(Error.Forbidden("You do not have authorization to view groups for this branch."));

        var allCoaches = await _coachRepository.GetAllAsync(ct);
        var groupCoaches = allCoaches.Where(c => c.GroupId == group.Id && c.IsActive && c.UnassignedDate == null).ToList();

        var coachDtos = new List<GroupCoachDto>();
        foreach (var coach in groupCoaches)
        {
            var staffRes = await _staffReader.GetByIdAsync(tenantId, coach.StaffMemberId, ct);
            coachDtos.Add(new GroupCoachDto(
                coach.Id,
                coach.GroupId,
                coach.StaffMemberId,
                staffRes.IsSuccess ? staffRes.Value.FullName : "Unknown Coach",
                staffRes.IsSuccess ? staffRes.Value.Email : null,
                coach.Role.ToString(),
                coach.AssignedDate,
                coach.UnassignedDate,
                coach.IsActive
            ));
        }

        IReadOnlyList<int>? scheduleDays = null;
        if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
        {
            scheduleDays = group.ScheduleDaysOfWeek
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToList();
        }

        var program = _programRepository != null ? await _programRepository.GetByIdAsync(offering.ProgramId, ct) : null;
        var season = _seasonRepository != null ? await _seasonRepository.GetByIdAsync(offering.SeasonId, ct) : null;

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
            season != null ? AcademyAgePolicy.SeasonReferenceYear(season.StartDate, season.EndDate) : null,
            GroupCapacityPolicy.GetCapacityStatus(group.ActiveMemberCount, group.MaxCapacity).ToString()
        );
    }
}

// ==========================================
// 3. Get Group Roster (Active / Historical Members)
// ==========================================
public sealed record GetGroupRosterQuery(
    Guid GroupId,
    bool ActiveOnly = true
) : IRequest<Result<IReadOnlyList<GroupRosterItemDto>>>;

public sealed class GetGroupRosterQueryHandler : IRequestHandler<GetGroupRosterQuery, Result<IReadOnlyList<GroupRosterItemDto>>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetGroupRosterQueryHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<GroupRosterItemDto>>> Handle(GetGroupRosterQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<IReadOnlyList<GroupRosterItemDto>>(Error.Forbidden("You do not have authorization to view groups for this branch."));

        var allMemberships = await _membershipRepository.GetAllAsync(ct);
        var groupMemberships = allMemberships.Where(m => m.GroupId == group.Id && m.TenantId == tenantId);

        if (request.ActiveOnly)
        {
            groupMemberships = groupMemberships.Where(m => m.Status == GroupMembershipStatus.Active);
        }

        var roster = new List<GroupRosterItemDto>();

        foreach (var membership in groupMemberships.OrderBy(m => m.StartDate))
        {
            var athlete = await _athleteRepository.GetByIdAsync(membership.AthleteId, ct);
            var enrollment = await _enrollmentRepository.GetByIdAsync(membership.EnrollmentId, ct);

            roster.Add(new GroupRosterItemDto(
                membership.Id,
                membership.AthleteId,
                athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : "Unknown Athlete",
                athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : "رياضي غير معروف",
                athlete?.DateOfBirth,
                athlete?.Gender,
                membership.EnrollmentId,
                enrollment != null ? enrollment.Status.ToString() : "Unknown",
                membership.StartDate,
                membership.Status.ToString(),
                athlete?.GuardianName,
                athlete?.EmergencyContactPhone
            ));
        }

        return roster;
    }
}

// ==========================================
// 4. Get Available Qualified Coaches
// ==========================================
public sealed record GetAvailableCoachesQuery(Guid? SportId = null) : IRequest<Result<IReadOnlyList<AvailableCoachDto>>>;

public sealed class GetAvailableCoachesQueryHandler : IRequestHandler<GetAvailableCoachesQuery, Result<IReadOnlyList<AvailableCoachDto>>>
{
    private readonly IAcademySportsContract _sportsCoreContract;
    private readonly IStaffReader _staffReader;
    private readonly ICurrentUser _currentUser;

    public GetAvailableCoachesQueryHandler(
        IAcademySportsContract sportsCoreContract,
        IStaffReader staffReader,
        ICurrentUser currentUser)
    {
        _sportsCoreContract = sportsCoreContract;
        _staffReader = staffReader;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<AvailableCoachDto>>> Handle(GetAvailableCoachesQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<IReadOnlyList<AvailableCoachDto>>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var coachProfiles = await _sportsCoreContract.GetActiveCoachesBySportAsync(tenantId, request.SportId, ct);

        var result = new List<AvailableCoachDto>();
        foreach (var profile in coachProfiles)
        {
            var staffRes = await _staffReader.GetByIdAsync(tenantId, profile.StaffMemberId, ct);
            if (staffRes.IsSuccess && staffRes.Value.IsActive)
            {
                result.Add(new AvailableCoachDto(
                    profile.StaffMemberId,
                    staffRes.Value.FullName,
                    staffRes.Value.Email,
                    profile.SportId,
                    profile.SportNameEn,
                    profile.QualificationLevel,
                    profile.LicenseExpiryDate
                ));
            }
        }

        return result;
    }
}
