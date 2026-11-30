using Academy.Domain.Enums;

namespace Academy.Application.DTOs;

public sealed record TrainingSessionSchedule(
    Guid GroupId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    string? ObjectivesEn,
    string? ObjectivesAr,
    TrainingSessionLocationMode LocationMode,
    Guid? ExternalLocationId,
    string? PartnerReservationReference,
    Guid? VenueReservationId,
    IReadOnlyList<Guid>? CoachStaffMemberIds,
    Guid? SubstituteCoachStaffMemberId,
    string? ExpectedVersion = null
);

public sealed record SessionCoachDto(Guid StaffMemberId, string FullName, bool IsSubstitute);

public sealed record TrainingSessionDto(
    Guid Id,
    Guid GroupId,
    string GroupNameEn,
    string GroupNameAr,
    Guid OfferingId,
    string OfferingNameEn,
    string OfferingNameAr,
    Guid BranchId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    string? ObjectivesEn,
    string? ObjectivesAr,
    string LocationMode,
    Guid? ExternalLocationId,
    string? LocationNameEn,
    string? LocationNameAr,
    string? PartnerReservationReference,
    Guid? VenueReservationId,
    string Status,
    string? CancellationReason,
    IReadOnlyList<SessionCoachDto> Coaches,
    string Version,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record TrainingSessionsPage(
    IReadOnlyList<TrainingSessionDto> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public sealed record TrainingSessionGroupContextDto(
    Guid BranchId,
    string BranchName,
    string? TimeZoneId,
    Guid SportId
);

public sealed record TrainingSessionFilter(
    int Page = 1,
    int PageSize = 25,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    Guid? BranchId = null,
    Guid? GroupId = null,
    TrainingSessionStatus? Status = null,
    Guid? CoachStaffMemberId = null
)
{
    public bool IsValid() =>
        Page is >= 1 and <= 1_000_000
        && PageSize is >= 1 and <= 100
        && FromUtc is not { Kind: not DateTimeKind.Utc }
        && ToUtc is not { Kind: not DateTimeKind.Utc }
        && !(ToUtc <= FromUtc)
        && (Status is not { } status || Enum.IsDefined(status));
}
