namespace Venue.Domain.Entities;

/// <summary>
/// Bitmask of the week's days a resource operates on. Deliberately independent of
/// <see cref="DayOfWeek"/> (which is not a flags enum) so it can be stored as a single int.
/// </summary>
[Flags]
public enum OperatingDays
{
    /// <summary>No operating days selected.</summary>
    None = 0,

    /// <summary>Sunday operating day flag.</summary>
    Sunday = 1 << 0,

    /// <summary>Monday operating day flag.</summary>
    Monday = 1 << 1,

    /// <summary>Tuesday operating day flag.</summary>
    Tuesday = 1 << 2,

    /// <summary>Wednesday operating day flag.</summary>
    Wednesday = 1 << 3,

    /// <summary>Thursday operating day flag.</summary>
    Thursday = 1 << 4,

    /// <summary>Friday operating day flag.</summary>
    Friday = 1 << 5,

    /// <summary>Saturday operating day flag.</summary>
    Saturday = 1 << 6,

    /// <summary>All seven days of the week combined.</summary>
    All = Sunday | Monday | Tuesday | Wednesday | Thursday | Friday | Saturday,
}
