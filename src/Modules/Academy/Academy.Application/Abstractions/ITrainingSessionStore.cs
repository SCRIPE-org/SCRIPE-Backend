using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;

namespace Academy.Application.Abstractions;

public interface ITrainingSessionStore
{
    Task<TrainingSessionsPage> ListAsync(
        Guid tenantId,
        SessionPermissionScope scope,
        Guid? actorStaffId,
        TrainingSessionFilter filter,
        CancellationToken ct
    );
    Task<TrainingSessionsPage> ListAsync(
        Guid tenantId,
        SessionPermissionScope scope,
        Guid? actorStaffId,
        TrainingSessionFilter filter,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    ) => ListAsync(tenantId, scope, actorStaffId, filter, ct);
    Task<IReadOnlyList<Guid>> ListDistinctBranchIdsAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);
    Task<TrainingSession?> FindAsync(
        Guid tenantId,
        Guid sessionId,
        bool track,
        CancellationToken ct
    );
    Task<IReadOnlyList<TrainingSessionCoach>> CoachesAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct
    );
    Task<IReadOnlyList<Guid>> GroupCoachIdsAsync(
        Guid tenantId,
        Guid groupId,
        DateOnly date,
        CancellationToken ct
    );
    Task<bool> SaveScheduleAsync(
        TrainingSession session,
        bool create,
        IReadOnlyList<SessionCoachDto> coaches,
        CancellationToken ct
    );
    Task<bool> SaveTransitionAsync(TrainingSession session, CancellationToken ct);
}

public static class TrainingSessionProjection
{
    public static TrainingSessionDto ToDto(
        this TrainingSession session,
        IEnumerable<SessionCoachDto> coaches
    ) =>
        new(
            session.Id,
            session.GroupId,
            session.GroupNameEn,
            session.GroupNameAr,
            session.OfferingId,
            session.OfferingNameEn,
            session.OfferingNameAr,
            session.BranchId,
            DateTime.SpecifyKind(session.StartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(session.EndUtc, DateTimeKind.Utc),
            session.TimeZoneId,
            session.ObjectivesEn,
            session.ObjectivesAr,
            session.LocationMode.ToString(),
            session.ExternalLocationId,
            session.LocationNameEn,
            session.LocationNameAr,
            session.PartnerReservationReference,
            session.VenueReservationId,
            session.Status.ToString(),
            session.CancellationReason,
            coaches
                .OrderBy(x => x.IsSubstitute)
                .ThenBy(x => x.FullName, StringComparer.Ordinal)
                .ToArray(),
            Convert.ToBase64String(session.RowVersion ?? []),
            DateTime.SpecifyKind(session.CreatedAt, DateTimeKind.Utc),
            session.ModifiedAt is { } modified
                ? DateTime.SpecifyKind(modified, DateTimeKind.Utc)
                : null
        );

    public static SessionCoachDto ToDto(this TrainingSessionCoach coach) =>
        new(coach.StaffMemberId, coach.FullName, coach.IsSubstitute);
}
