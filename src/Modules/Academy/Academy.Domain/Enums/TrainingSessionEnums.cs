namespace Academy.Domain.Enums;

public enum TrainingSessionStatus
{
    Scheduled = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4,
}

public enum TrainingSessionLocationMode
{
    ExternalLocation = 1,
    PartnerReference = 2,
    InternalVenue = 3,
}
