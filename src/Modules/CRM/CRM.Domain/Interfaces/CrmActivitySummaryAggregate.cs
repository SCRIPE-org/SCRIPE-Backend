namespace CRM.Domain.Interfaces;

/// <summary>
/// SQL-pushed visible sales activity counts grouped by activity kind and cross-module links.
/// </summary>
public sealed record CrmActivitySummaryAggregate(
    int TotalActivitiesCount,
    int NotesCount,
    int CallsCount,
    int MeetingsCount,
    int CommunicationsSentCount,
    int FollowUpsScheduledCount
);
