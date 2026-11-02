namespace CRM.Domain.Enums;

/// <summary>
/// Classification of commercial sales activities on the append-only CRM timeline (D5/B).
/// </summary>
public enum SalesActivityKind
{
    Note = 0,
    CallLog = 1,
    MeetingLog = 2,
    StageMoved = 3,
    OwnerAssigned = 4,
    Qualified = 5,
    PartyLinked = 6,
    ClosedWon = 7,
    ClosedLost = 8,
    Reopened = 9,
    FollowUpLinked = 10,
    CommunicationSent = 11,
    FulfillmentRequested = 12,
    LegacyImported = 13
}
