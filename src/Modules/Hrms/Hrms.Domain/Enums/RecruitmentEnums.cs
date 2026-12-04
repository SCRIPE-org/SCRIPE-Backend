namespace Hrms.Domain.Enums;

/// <summary>
/// Recruitment pipeline stage for a candidate.
/// </summary>
public enum CandidateStatus
{
    New = 0,
    Screening = 1,
    InterviewScheduled = 2,
    Interviewed = 3,
    Accepted = 4,
    Rejected = 5,
    Withdrawn = 6,
}

/// <summary>
/// Format / category of a candidate interview round.
/// </summary>
public enum InterviewType
{
    PhoneScreen = 0,
    Technical = 1,
    HR = 2,
    Panel = 3,
    PracticalField = 4,
    FinalExecutive = 5,
}

/// <summary>
/// Lifecycle status of a candidate interview round.
/// </summary>
public enum InterviewStatus
{
    Scheduled = 0,
    Rescheduled = 1,
    Completed = 2,
    Cancelled = 3,
}

/// <summary>
/// Evaluation recommendation for a completed interview round.
/// </summary>
public enum InterviewRecommendation
{
    Pending = 0,
    StrongHire = 1,
    Hire = 2,
    Hold = 3,
    NoHire = 4,
}

/// <summary>
/// Document classification for candidate recruitment attachments.
/// </summary>
public enum CandidateDocumentType
{
    CV = 0,
    CoverLetter = 1,
    Portfolio = 2,
    Certificate = 3,
    NationalIdCopy = 4,
    Other = 5,
}
