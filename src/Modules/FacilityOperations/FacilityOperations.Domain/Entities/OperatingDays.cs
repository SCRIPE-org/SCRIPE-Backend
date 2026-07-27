namespace FacilityOperations.Domain.Entities;

/// <summary>
/// Bitmask of the week's days a resource operates on. Deliberately independent of
/// <see cref="DayOfWeek"/> (which is not a flags enum) so it can be stored as a single int.
/// </summary>
[Flags]
public enum OperatingDays
{
    None = 0,
    Sunday = 1 << 0,
    Monday = 1 << 1,
    Tuesday = 1 << 2,
    Wednesday = 1 << 3,
    Thursday = 1 << 4,
    Friday = 1 << 5,
    Saturday = 1 << 6,
    All = Sunday | Monday | Tuesday | Wednesday | Thursday | Friday | Saturday,
}
