namespace CRM.Application.DTOs.Reports;

/// <summary>
/// Scoped commercial activity and follow-up execution summary.
/// </summary>
public sealed record ActivitySummaryDto(
    int TotalActivitiesCount,
    int NotesCount,
    int CallsCount,
    int MeetingsCount,
    int CommunicationsSentCount,
    int FollowUpsScheduledCount
);
