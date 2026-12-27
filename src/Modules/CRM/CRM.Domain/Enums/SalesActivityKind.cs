namespace CRM.Domain.Enums;

/// <summary>
/// Classification of commercial sales activities on the append-only CRM timeline (D5/B).
/// </summary>
public enum SalesActivityKind
{
    /// <summary>Free-form unstructured commercial note or internal memo.</summary>
    Note = 0,

    /// <summary>Logged phone or voice call summary.</summary>
    CallLog = 1,

    /// <summary>Logged commercial in-person or video conference meeting.</summary>
    MeetingLog = 2,

    /// <summary>System-generated event capturing opportunity stage movement.</summary>
    StageMoved = 3,

    /// <summary>System-generated event capturing owner reassignment.</summary>
    OwnerAssigned = 4,

    /// <summary>System-generated event recording lead qualification decision.</summary>
    Qualified = 5,

    /// <summary>System-generated event recording contact verification linkage.</summary>
    ContactLinked = 6,

    /// <summary>System-generated event capturing deal closed won outcome.</summary>
    ClosedWon = 7,

    /// <summary>System-generated event capturing deal closed lost outcome.</summary>
    ClosedLost = 8,

    /// <summary>System-generated event capturing deal reopen transition.</summary>
    Reopened = 9,

    /// <summary>Follow-up task scheduled in WorkManagement module.</summary>
    FollowUpLinked = 10,

    /// <summary>Outbound email or proposal communication dispatched to client.</summary>
    CommunicationSent = 11,

    /// <summary>Downstream operational service fulfillment request initiated.</summary>
    FulfillmentRequested = 12,

    /// <summary>Legacy activity imported during initial data migration.</summary>
    LegacyImported = 13,
}
