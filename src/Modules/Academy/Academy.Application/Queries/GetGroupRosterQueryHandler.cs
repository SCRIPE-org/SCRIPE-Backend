using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

/// <summary>
/// Queries the enrolled member roster for an Academy training group.
/// </summary>
/// <param name="GroupId">Target training group identifier.</param>
/// <param name="ActiveOnly">When true, returns only currently active memberships.</param>
public sealed record GetGroupRosterQuery(Guid GroupId, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<GroupRosterItemDto>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Academy.Enabled";
}

/// <summary>
/// Handles <see cref="GetGroupRosterQuery"/> using batched athlete and enrollment repository reads.
/// </summary>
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
        var orderedMemberships = (
            request.ActiveOnly
                ? allMemberships.Where(m => m.Status == GroupMembershipStatus.Active)
                : allMemberships
        )
            .OrderBy(m => m.StartDate)
            .ToList();

        var athletesById = await LoadEntitiesByIdsAsync(
            _athleteRepository,
            orderedMemberships.Select(m => m.AthleteId),
            ct
        );
        var enrollmentsById = await LoadEntitiesByIdsAsync(
            _enrollmentRepository,
            orderedMemberships.Select(m => m.EnrollmentId),
            ct
        );

        var roster = new List<GroupRosterItemDto>(orderedMemberships.Count);
        foreach (var membership in orderedMemberships)
        {
            athletesById.TryGetValue(membership.AthleteId, out var athlete);
            enrollmentsById.TryGetValue(membership.EnrollmentId, out var enrollment);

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

    private static async Task<Dictionary<Guid, TEntity>> LoadEntitiesByIdsAsync<TEntity>(
        IAcademyRepository<TEntity> repository,
        IEnumerable<Guid> ids,
        CancellationToken ct
    )
        where TEntity : Core.Domain.Primitives.Entity<Guid>
    {
        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        var map = new Dictionary<Guid, TEntity>(distinctIds.Count);
        if (distinctIds.Count == 0)
            return map;

        var batched = await repository.FindByIdsAsync(distinctIds, ct);
        if (batched is IDictionary<Guid, TEntity>)
        {
            foreach (var (id, entity) in batched)
                map[id] = entity;
            return map;
        }

        // Mock-safe fallback only when test doubles stub single-entity GetByIdAsync without FindByIdsAsync.
        foreach (var id in distinctIds)
        {
            var entity = await repository.GetByIdAsync(id, ct);
            if (entity != null)
                map[id] = entity;
        }

        return map;
    }
}
