namespace Hrms.Domain.Enums;

/// <summary>
/// Statutory overtime rate categories under Egyptian Labor Law No. 12/2003 (Art. 85) &amp; Law 14/2025.
/// Legacy records keep <see cref="None"/> to preserve backward-compatible payroll behavior.
/// </summary>
public enum EgyptianOvertimeCategory
{
    None = 0,
    Daytime = 1,       // 1.35x hourly equivalent
    Nighttime = 2,     // 1.70x hourly equivalent
    WeeklyRestDay = 3, // 2.00x hourly equivalent
    PublicHoliday = 4, // 2.00x hourly equivalent
}

/// <summary>Attendance state used by a site foreman on the daily crew muster roll.</summary>
public enum MusterAttendanceState
{
    Present = 1,
    HalfDay = 2,
    Absent = 3,
}

/// <summary>Separation reason governing Egyptian End-of-Service gratuity scaling.</summary>
public enum EndOfServiceReason
{
    Resignation = 1,
    EmployerTermination = 2,
    ContractExpiry = 3,
    Retirement = 4,
    MutualAgreement = 5,
}

/// <summary>Lifecycle status of an End-of-Service Settlement &amp; clearance record.</summary>
public enum EndOfServiceStatus
{
    Draft = 0,
    PendingClearance = 1,
    Approved = 2,
    Finalized = 3,
    Cancelled = 4,
}
