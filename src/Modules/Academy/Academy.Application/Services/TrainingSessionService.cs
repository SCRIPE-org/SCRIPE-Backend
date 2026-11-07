using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Localization;
using SportsCore.Application.Contracts;

namespace Academy.Application.Services;

public sealed class TrainingSessionService(
    ICurrentUser user,
    ITrainingSessionStore store,
    IAcademyRepository<TrainingGroup> groups,
    IAcademyRepository<ProgramOffering> offerings,
    IAcademyRepository<AcademyProgram> programs,
    IAcademyRepository<ExternalLocation> locations,
    IBranchOperationsReader branches,
    IStaffReader staff,
    ISportsCoreContract sports,
    IStringLocalizer<TrainingSessionService> messages)
{
    private const int MaxCoaches = 12;

    public async Task<Result<TrainingSessionsPage>> ListAsync(TrainingSessionFilter filter, CancellationToken ct)
    {
        if (user.TenantId is not { } tenant || !user.HasPermission(SessionAccessPolicy.View))
            return Denied();
        if (filter.Page is < 1 or > 1_000_000 || filter.PageSize is < 1 or > 100
            || filter.FromUtc is { Kind: not DateTimeKind.Utc }
            || filter.ToUtc is { Kind: not DateTimeKind.Utc }
            || filter.ToUtc <= filter.FromUtc
            || (filter.Status is { } status && !Enum.IsDefined(status)))
            return Invalid("filter");

        var scope = SessionAccessPolicy.GetScope(user, SessionAccessPolicy.View);
        var actorStaffId = scope.AssignmentOnly ? await ActorStaffIdAsync(tenant, ct) : null;
        return await store.ListAsync(tenant, scope, actorStaffId, filter, ct);
    }

    public async Task<Result<TrainingSessionDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var found = await FindAuthorizedAsync(id, SessionAccessPolicy.View, track: false, ct);
        return found.IsSuccess
            ? found.Value.Session.ToDto(found.Value.Coaches.Select(c => c.ToDto()))
            : found.Error;
    }

    public async Task<Result<TrainingSessionGroupContextDto>> GetGroupContextAsync(Guid groupId, CancellationToken ct)
    {
        if (user.TenantId is not { } tenant || !user.HasPermission(SessionAccessPolicy.View)
            || !(user.HasPermission(SessionAccessPolicy.Create) || user.HasPermission(SessionAccessPolicy.Update)))
            return Denied();

        var target = await ResolveGroupAsync(tenant, groupId, ct);
        if (target.IsFailure) return target.Error;

        var branchId = target.Value.Offering.BranchId;
        if (!SessionAccessPolicy.CanAccess(user, tenant, branchId, SessionAccessPolicy.Create, false)
            && !SessionAccessPolicy.CanAccess(user, tenant, branchId, SessionAccessPolicy.Update, false))
            return Missing();

        var branch = await branches.GetActiveByIdAsync(tenant, branchId, ct);
        if (branch.IsFailure) return Missing();
        var program = await programs.GetByIdAsync(target.Value.Offering.ProgramId, ct);
        if (program is null || program.TenantId != tenant || program.IsDeleted) return Missing();
        return new TrainingSessionGroupContextDto(branchId, branch.Value.BranchName,
            TrainingSessionTime.ResolveZone(branch.Value.TimeZoneId)?.Id, program.SportId);
    }

    public async Task<Result<TrainingSessionDto>> CreateAsync(TrainingSessionSchedule request, CancellationToken ct)
    {
        if (user.TenantId is not { } tenant || !user.HasPermission(SessionAccessPolicy.Create))
            return Denied();

        var resolved = await ValidateScheduleAsync(tenant, request, SessionAccessPolicy.Create, false, ct);
        if (resolved.IsFailure) return resolved.Error;

        var session = new TrainingSession { Id = Guid.NewGuid(), TenantId = tenant };
        ApplySchedule(session, request, resolved.Value);
        if (!await store.SaveScheduleAsync(session, true, resolved.Value.Coaches, ct))
            return Conflict();

        return session.ToDto(resolved.Value.Coaches);
    }

    public async Task<Result<TrainingSessionDto>> RescheduleAsync(Guid id, TrainingSessionSchedule request, CancellationToken ct)
    {
        var found = await FindAuthorizedAsync(id, SessionAccessPolicy.Update, track: true, ct);
        if (found.IsFailure) return found.Error;
        var (session, _) = found.Value;

        var versionError = ValidateVersion(session, request.ExpectedVersion);
        if (versionError is not null) return versionError;
        if (session.Status != TrainingSessionStatus.Scheduled)
            return Invalid("transition");
        if (request.GroupId != session.GroupId)
            return Invalid("changeGroup");

        var resolved = await ValidateScheduleAsync(session.TenantId!.Value, request,
            SessionAccessPolicy.Update, assigned: true, ct);
        if (resolved.IsFailure) return resolved.Error;
        if (resolved.Value.Offering.Id != session.OfferingId || resolved.Value.Offering.BranchId != session.BranchId)
            return Invalid("changeGroup");

        ApplySchedule(session, request, resolved.Value);
        if (!await store.SaveScheduleAsync(session, false, resolved.Value.Coaches, ct))
            return Conflict();

        return session.ToDto(resolved.Value.Coaches);
    }

    public async Task<Result<TrainingSessionDto>> TransitionAsync(Guid id, TrainingSessionStatus target,
        string? expectedVersion, string? cancellationReason, CancellationToken ct)
    {
        var permission = target == TrainingSessionStatus.Cancelled ? SessionAccessPolicy.Cancel : SessionAccessPolicy.Update;
        var found = await FindAuthorizedAsync(id, permission, track: true, ct);
        if (found.IsFailure) return found.Error;
        var (session, coaches) = found.Value;

        var versionError = ValidateVersion(session, expectedVersion);
        if (versionError is not null) return versionError;
        if (target == TrainingSessionStatus.Cancelled
            && (string.IsNullOrWhiteSpace(cancellationReason) || cancellationReason.Length > 500))
            return Invalid("cancellationReason");
        if (!session.TryTransition(target, cancellationReason?.Trim()))
            return Invalid("transition");

        if (!await store.SaveTransitionAsync(session, ct))
            return Conflict();

        return session.ToDto(coaches.Select(c => c.ToDto()));
    }

    private async Task<Result<(TrainingSession Session, IReadOnlyList<TrainingSessionCoach> Coaches)>> FindAuthorizedAsync(
        Guid id, string permission, bool track, CancellationToken ct)
    {
        if (user.TenantId is not { } tenant || !user.HasPermission(permission))
            return Denied();

        var session = await store.FindAsync(tenant, id, track, ct);
        if (session is null) return Missing();

        var scope = SessionAccessPolicy.GetScope(user, permission);
        if (!scope.Allows(session.BranchId, true)) return Missing();
        var coaches = await store.CoachesAsync(tenant, id, ct);
        if (scope.AssignmentOnly)
        {
            var staffId = await ActorStaffIdAsync(tenant, ct);
            if (!staffId.HasValue || !coaches.Any(c => c.StaffMemberId == staffId))
                return Missing();
        }

        return (session, coaches);
    }

    private Task<Guid?> ActorStaffIdAsync(Guid tenant, CancellationToken ct) =>
        user.Id is { } id ? staff.GetActiveStaffIdForUserAsync(tenant, id, ct) : Task.FromResult<Guid?>(null);

    private async Task<Result<(TrainingGroup Group, ProgramOffering Offering)>> ResolveGroupAsync(
        Guid tenant, Guid groupId, CancellationToken ct)
    {
        var group = await groups.GetByIdAsync(groupId, ct);
        if (group is null || group.TenantId != tenant || group.IsDeleted) return Missing();
        var offering = await offerings.GetByIdAsync(group.OfferingId, ct);
        if (offering is null || offering.TenantId != tenant || offering.IsDeleted) return Missing();
        return (group, offering);
    }

    private async Task<Result<ResolvedSchedule>> ValidateScheduleAsync(Guid tenant, TrainingSessionSchedule request,
        string permission, bool assigned, CancellationToken ct)
    {
        var groupResult = await ResolveGroupAsync(tenant, request.GroupId, ct);
        if (groupResult.IsFailure) return groupResult.Error;
        var (group, offering) = groupResult.Value;

        if (!SessionAccessPolicy.CanAccess(user, tenant, offering.BranchId, permission, assigned))
            return Missing();
        if (group.Status != TrainingGroupStatus.Active || !group.IsActive || !offering.IsActive
            || offering.Status is not (OfferingStatus.OpenForEnrollment or OfferingStatus.InProgress))
            return Invalid("groupInactive");

        var branch = await branches.GetActiveByIdAsync(tenant, offering.BranchId, ct);
        if (branch.IsFailure) return Missing();

        if (request.StartUtc.Kind != DateTimeKind.Utc || request.EndUtc.Kind != DateTimeKind.Utc
            || request.EndUtc <= request.StartUtc)
            return Invalid("timeRange");

        var inputZone = TrainingSessionTime.ResolveZone(request.TimeZoneId);
        var branchZone = string.IsNullOrWhiteSpace(branch.Value.TimeZoneId)
            ? inputZone : TrainingSessionTime.ResolveZone(branch.Value.TimeZoneId);
        if (inputZone is null || branchZone is null || !inputZone.HasSameRules(branchZone))
            return Invalid("timeZone");

        var localStart = TrainingSessionTime.LocalDate(request.StartUtc, branchZone);
        var localEnd = TrainingSessionTime.LocalDate(request.EndUtc.AddTicks(-1), branchZone);
        if (localStart < offering.StartDate || localEnd > offering.EndDate)
            return Invalid("offeringDates");
        if (request.ObjectivesEn?.Length > 1000 || request.ObjectivesAr?.Length > 1000)
            return Invalid("objectivesLength");

        var location = await ResolveLocationAsync(tenant, offering.BranchId, request, ct);
        if (location.IsFailure) return location.Error;

        var program = await programs.GetByIdAsync(offering.ProgramId, ct);
        if (program is null || program.TenantId != tenant || program.IsDeleted)
            return Missing();

        var coaches = await ValidateCoachesAsync(tenant, group.Id, program, request, localStart, localEnd, ct);
        if (coaches.IsFailure) return coaches.Error;

        return new ResolvedSchedule(group, offering, location.Value, branchZone.Id, localStart, coaches.Value);
    }

    private async Task<Result<ExternalLocation>> ResolveLocationAsync(
        Guid tenant, Guid branch, TrainingSessionSchedule request, CancellationToken ct)
    {
        if (request.LocationMode == TrainingSessionLocationMode.InternalVenue)
            return Invalid("internalVenueUnavailable");
        if (request.LocationMode is not (TrainingSessionLocationMode.ExternalLocation or TrainingSessionLocationMode.PartnerReference)
            || request.VenueReservationId.HasValue || request.ExternalLocationId is not { } locationId)
            return Invalid("location");
        if (request.LocationMode == TrainingSessionLocationMode.PartnerReference
            ? string.IsNullOrWhiteSpace(request.PartnerReservationReference) || request.PartnerReservationReference.Length > 200
            : !string.IsNullOrWhiteSpace(request.PartnerReservationReference))
            return Invalid("partnerReference");

        var location = await locations.GetByIdAsync(locationId, ct);
        if (location is not { IsDeleted: false, IsActive: true } || location.TenantId != tenant
            || (location.BranchId.HasValue && location.BranchId != branch))
            return Missing();
        return location;
    }

    private async Task<Result<IReadOnlyList<SessionCoachDto>>> ValidateCoachesAsync(Guid tenant, Guid groupId,
        AcademyProgram program, TrainingSessionSchedule request, DateOnly localStart, DateOnly localEnd, CancellationToken ct)
    {
        var coachIds = request.CoachStaffMemberIds ?? [];
        var substitute = request.SubstituteCoachStaffMemberId;
        if (coachIds.Count + (substitute.HasValue ? 1 : 0) is < 1 or > MaxCoaches
            || coachIds.Contains(Guid.Empty) || coachIds.Distinct().Count() != coachIds.Count
            || (substitute.HasValue && (substitute == Guid.Empty || coachIds.Contains(substitute.Value))))
            return Invalid("coachSelection");

        var assigned = await store.GroupCoachIdsAsync(tenant, groupId, localStart, ct);
        if (coachIds.Any(id => !assigned.Contains(id)))
            return Invalid("coachNotAssigned");

        var choices = new List<SessionCoachDto>();
        foreach (var id in substitute.HasValue ? coachIds.Append(substitute.Value) : coachIds)
        {
            var staffResult = await staff.GetByIdAsync(tenant, id, ct);
            if (staffResult.IsFailure || staffResult.Value.TenantId != tenant || !staffResult.Value.IsActive)
                return Missing();
            var profiles = await sports.GetCoachProfilesAsync(id, ct);
            if (!profiles.Any(p => p.TenantId == tenant && p.StaffMemberId == id
                && p.SportId == program.SportId && p.IsActive
                && (!program.DisciplineId.HasValue || !p.DisciplineId.HasValue || p.DisciplineId == program.DisciplineId)
                && (!p.LicenseExpiryDate.HasValue || p.LicenseExpiryDate.Value >= localEnd)))
                return Invalid("coachQualification");
            choices.Add(new(id, staffResult.Value.FullName, id == substitute));
        }

        return choices;
    }

    private static void ApplySchedule(TrainingSession session, TrainingSessionSchedule request, ResolvedSchedule resolved)
    {
        session.GroupId = resolved.Group.Id;
        session.GroupNameEn = resolved.Group.NameEn;
        session.GroupNameAr = resolved.Group.NameAr;
        session.OfferingId = resolved.Offering.Id;
        session.OfferingNameEn = resolved.Offering.NameEn;
        session.OfferingNameAr = resolved.Offering.NameAr;
        session.BranchId = resolved.Offering.BranchId;
        session.StartUtc = request.StartUtc;
        session.EndUtc = request.EndUtc;
        session.TimeZoneId = resolved.TimeZoneId;
        session.OccurrenceDate = resolved.OccurrenceDate;
        session.ObjectivesEn = Clean(request.ObjectivesEn);
        session.ObjectivesAr = Clean(request.ObjectivesAr);
        session.LocationMode = request.LocationMode;
        session.ExternalLocationId = resolved.Location.Id;
        session.LocationNameEn = resolved.Location.NameEn;
        session.LocationNameAr = resolved.Location.NameAr;
        session.PartnerReservationReference = Clean(request.PartnerReservationReference);
    }

    private Error? ValidateVersion(TrainingSession session, string? expected) =>
        string.IsNullOrWhiteSpace(expected) || expected.Length > 64
            ? Invalid("expectedVersion")
            : string.Equals(expected, Convert.ToBase64String(session.RowVersion ?? []), StringComparison.Ordinal)
                ? null : Conflict();

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private Error Denied() => Error.Forbidden("sessions.forbidden", messages["sessions.forbidden"]);
    private Error Missing() => Error.NotFound("sessions.notFound", messages["sessions.notFound"]);
    private Error Conflict() => Error.Conflict("sessions.conflict", messages["sessions.conflict"]);
    private Error Invalid(string key) => Error.Validation($"sessions.{key}", messages[$"sessions.{key}"]);

    private sealed record ResolvedSchedule(TrainingGroup Group, ProgramOffering Offering, ExternalLocation Location,
        string TimeZoneId, DateOnly OccurrenceDate, IReadOnlyList<SessionCoachDto> Coaches);
}
