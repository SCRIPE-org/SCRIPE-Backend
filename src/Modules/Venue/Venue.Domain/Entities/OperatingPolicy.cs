namespace Venue.Domain.Entities;

/// <summary>
/// Owned value object: the operating window and setup/cleanup buffers for one
/// <see cref="FacilityResourceProfile"/>. Raw data only — validation (IANA timezone id,
/// opens-before-closes) happens in the Application layer using the Core time/timezone
/// kernel (<c>Core.Application.Scheduling.TimeZoneContext</c>); Domain has no dependency
/// on Core.Application and stores only the already-validated primitives.
/// </summary>
// ARCH-EXEMPT: Owned value object configured via OwnsOne (NOT AuditableEntity)
/// <summary>
/// Represents the OperatingPolicy type.
/// </summary>
public class OperatingPolicy
{
    /// <summary>Validated IANA timezone id business hours are expressed in (never "browser local").</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    public OperatingDays Days { get; set; } = OperatingDays.All;

    public TimeOnly OpensAt { get; set; }

    public TimeOnly ClosesAt { get; set; }

    /// <summary>Minutes blocked before a booking's start for setup (0 = none).</summary>
    public int SetupBufferMinutes { get; set; }

    /// <summary>Minutes blocked after a booking's end for cleanup (0 = none).</summary>
    public int CleanupBufferMinutes { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
