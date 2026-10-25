namespace Academy.Domain.Enums;

public enum ProgramStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

public enum OfferingStatus
{
    Draft = 1,
    OpenForEnrollment = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5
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
    Cancelled = 8
}

public enum EnrollmentStatus
{
    PendingFinance = 1,
    Active = 2,
    Paused = 3,
    Transferred = 4,
    Completed = 5,
    Cancelled = 6,
    Withdrawn = 7
}

public enum AttendanceStatus
{
    Scheduled = 1,
    Present = 2,
    AbsentUnexcused = 3,
    AbsentExcused = 4,
    Late = 5
}

public enum LocationType
{
    ExternalManaged = 1,
    InternalVenueReservation = 2
}
