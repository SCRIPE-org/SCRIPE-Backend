using Academy.Domain.Enums;

namespace Academy.Application.DTOs;

public sealed record TrainingGroupDto(
    Guid Id,
    Guid OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    Guid? BranchId,
    string NameEn,
    string NameAr,
    string? Code,
    int MinCapacity,
    int MaxCapacity,
    int ActiveMemberCount,
    string Status,
    string? ScheduleDescriptionEn,
    string? ScheduleDescriptionAr,
    IReadOnlyList<GroupCoachDto>? Coaches = null,
    IReadOnlyList<int>? ScheduleDaysOfWeek = null,
    string? ScheduleStartTime = null,
    string? ScheduleEndTime = null,
    string? ScheduleTimeZoneId = null,
    int? MinAge = null,
    int? MaxAge = null,
    int? SeasonReferenceYear = null,
    string? CapacityStatus = null,
    string? RowVersion = null
);

public sealed record GroupMembershipDto(
    Guid Id,
    Guid GroupId,
    string? GroupNameEn,
    string? GroupNameAr,
    Guid EnrollmentId,
    Guid AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    DateOnly StartDate,
    DateOnly? EndDate,
    string Status,
    string? TransferReason,
    string? RowVersion = null
);

public sealed record GroupCoachDto(
    Guid Id,
    Guid GroupId,
    Guid StaffMemberId,
    string? StaffFullName,
    string? StaffEmail,
    string Role,
    DateOnly AssignedDate,
    DateOnly? UnassignedDate,
    bool IsActive
);

public sealed record GroupRosterItemDto(
    Guid MembershipId,
    Guid AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    DateOnly? DateOfBirth,
    string? Gender,
    Guid EnrollmentId,
    string EnrollmentStatus,
    DateOnly StartDate,
    string Status,
    string? GuardianNameEn = null,
    [property: AstraFlow.Security.AstraSensitive] string? EmergencyPhone = null,
    string? EmergencyContactName = null,
    [property: AstraFlow.Security.AstraSensitive] string? EmergencyContactPhone = null
);

public sealed record AvailableCoachDto(
    Guid StaffMemberId,
    string FullName,
    string? Email,
    Guid SportId,
    string SportNameEn,
    string? QualificationLevel,
    DateOnly? LicenseExpiryDate,
    string SportNameAr = ""
);
