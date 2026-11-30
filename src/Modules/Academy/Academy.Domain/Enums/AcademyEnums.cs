namespace Academy.Domain.Enums;

public enum SeasonStatus
{
    Draft = 1,
    Active = 2,
    Closed = 3,
}

public enum ProgramStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3,
}

public enum ProgramLevel
{
    Beginner = 1,
    Intermediate = 2,
    Advanced = 3,
    Elite = 4,
}

public enum GenderCriteria
{
    Mixed = 1,
    BoysOnly = 2,
    GirlsOnly = 3,
}

public enum OfferingStatus
{
    Draft = 1,
    OpenForEnrollment = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5,
}

public enum TrialStatus
{
    Requested = 1,
    Scheduled = 2,
    Attended = 3,
    Evaluated = 4,
    Accepted = 5,
    Waitlisted = 6,
    Rejected = 7,
    Cancelled = 8,
}

public enum EnrollmentStatus
{
    Draft = 0,
    Review = 1,
    PendingFinance = 2,
    Active = 3,
    Paused = 4,
    Transferred = 5,
    Completed = 6,
    Cancelled = 7,
    Withdrawn = 8,
}

public enum AttendanceStatus
{
    Scheduled = 1,
    Present = 2,
    AbsentUnexcused = 3,
    AbsentExcused = 4,
    Late = 5,
    Medical = 6,
    Remote = 7,
}

public enum BillingStatus
{
    Unbilled = 1,
    Invoiced = 2,
    Paid = 3,
    Overdue = 4,
    Waived = 5,
}

public enum TrainingGroupStatus
{
    Draft = 1,
    Active = 2,
    Archived = 3,
}

public enum GroupMembershipStatus
{
    Active = 1,
    Transferred = 2,
    Ended = 3,
}

public enum GroupCoachRole
{
    HeadCoach = 1,
    AssistantCoach = 2,
}
